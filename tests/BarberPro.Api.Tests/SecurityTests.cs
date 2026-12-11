using System.Net;
using System.Net.Http.Json;

using BarberPro.Shared;

namespace BarberPro.Api.Tests;

// замечания преподавателя: скрытые ФИО для админа, блокировка, события безопасности в журнале
public class SecurityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Admin_SeesMaskedNames_ExceptOwn_StaffSeesFull()
    {
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        var users = await admin.GetFromJsonAsync<PagedResult<UserDto>>("/api/users?size=100");

        Assert.Equal("Дорохов Виктор Станиславович", users!.Items.Single(u => u.Email == "dorohov@barberpro.ru").FullName);
        Assert.Equal("Р******а И. П.", users.Items.Single(u => u.Email == "romanova@barberpro.ru").FullName);
        // email админ видит, по нему и работает с учётками
        Assert.Contains(users.Items, u => u.Email == "tikhonov.ae@mail.ru");

        var receptionist = await factory.ClientAsAsync("romanova@barberpro.ru");
        var clients = await receptionist.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?size=100");
        Assert.Contains(clients!.Items, c => c.DisplayName == "Тихонов Артур Эдуардович");
    }

    [Fact]
    public async Task Admin_SavesFormWithMaskedName_RealNameStays()
    {
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        var kovalev = await FindUserAsync(admin, "kovalev@barberpro.ru");

        var response = await admin.PutAsJsonAsync($"/api/users/{kovalev.UserId}", new UserSaveRequest
        {
            RoleId = kovalev.RoleId,
            FullName = kovalev.FullName, // пришло скрытым «К*****в Т. Р.»
            Email = kovalev.Email,
            Phone = "+79009998877",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // сам заявитель видит своё настоящее ФИО
        var self = await factory.ClientAsAsync("kovalev@barberpro.ru");
        var me = await self.GetFromJsonAsync<UserDto>("/api/auth/me");
        Assert.Equal("Ковалёв Тимур Русланович", me!.FullName);
        Assert.Equal("+79009998877", me.Phone);
    }

    [Fact]
    public async Task Block_CutsSessionAtOnce_AndUnblockLetsBack()
    {
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        var danilov = await factory.ClientAsAsync("danilov@barberpro.ru");
        var id = (await FindUserAsync(admin, "danilov@barberpro.ru")).UserId;

        var block = await admin.PostAsJsonAsync($"/api/users/{id}/block", new BlockRequest { Reason = "Уволен" });
        Assert.Equal(HttpStatusCode.NoContent, block.StatusCode);

        // старый access-токен ещё не истёк, но уже не принимается
        Assert.Equal(HttpStatusCode.Unauthorized, (await danilov.GetAsync("/api/visits")).StatusCode);
        var login = await LoginAsync("danilov@barberpro.ru", ApiFactory.SeedPassword);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.True((await FindUserAsync(admin, "danilov@barberpro.ru")).IsBlocked);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/users/{id}/unblock", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync("danilov@barberpro.ru", ApiFactory.SeedPassword)).StatusCode);

        var audit = await AuditAsync(admin, "action=LOGIN_BLOCKED");
        Assert.Contains(audit, a => a.ObjectId == id);
        Assert.Contains(await AuditAsync(admin, "action=BLOCK"), a => a.ObjectId == id && a.AfterData!.Contains("Уволен"));
    }

    [Fact]
    public async Task Admin_CannotBlockSelf()
    {
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        var id = (await FindUserAsync(admin, "dorohov@barberpro.ru")).UserId;

        var response = await admin.PostAsJsonAsync($"/api/users/{id}/block", new BlockRequest { Reason = "проверка" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task FailedLogin_And_Forbidden_And_NotFound_GoToAudit()
    {
        await LoginAsync("zaharov@barberpro.ru", "не тот пароль");
        var barber = await factory.ClientAsAsync("gumerov@barberpro.ru");
        Assert.Equal(HttpStatusCode.Forbidden, (await barber.GetAsync("/api/users")).StatusCode);
        var notFound = await barber.GetAsync("/api/admin-secret");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("Такого адреса в Api нет", (await notFound.Content.ReadFromJsonAsync<ErrorResponse>())!.Message);

        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        Assert.Contains(await AuditAsync(admin, "action=LOGIN_FAILED"), a => a.AfterData!.Contains("zaharov@barberpro.ru"));
        Assert.Contains(await AuditAsync(admin, "action=ACCESS_DENIED&user=gumerov"), a => a.AfterData!.Contains("/api/users"));
        Assert.Contains(await AuditAsync(admin, "action=NOT_FOUND"), a => a.AfterData!.Contains("/api/admin-secret"));
    }

    [Fact]
    public async Task AdminPanelLogin_ByNotAdmin_Returns403AndIsLogged()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = "safina@barberpro.ru", Password = ApiFactory.SeedPassword, App = "admin" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        Assert.Contains(await AuditAsync(admin, "action=ACCESS_DENIED"), a => a.AfterData!.Contains("admin-panel"));
    }

    [Fact]
    public async Task Audit_DateFilter_Works()
    {
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        var tomorrow = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd");
        var today = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");

        Assert.Empty(await AuditAsync(admin, $"from={tomorrow}"));
        Assert.NotEmpty(await AuditAsync(admin, $"from={today}&action=LOGIN"));
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });

    private static async Task<UserDto> FindUserAsync(HttpClient admin, string email) =>
        (await admin.GetFromJsonAsync<PagedResult<UserDto>>($"/api/users?search={email}"))!.Items.Single();

    private static async Task<IReadOnlyList<AuditEntryDto>> AuditAsync(HttpClient admin, string query) =>
        (await admin.GetFromJsonAsync<PagedResult<AuditEntryDto>>($"/api/audit?size=100&{query}"))!.Items;
}
