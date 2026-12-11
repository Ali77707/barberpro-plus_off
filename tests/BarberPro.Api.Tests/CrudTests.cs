using System.Net;
using System.Net.Http.Json;

using BarberPro.Shared;

namespace BarberPro.Api.Tests;

// Проверяю списки, коды ошибок и корзину на настоящей базе с тестовыми данными
public class CrudTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private HttpClient _api = null!;

    // все проверки здесь делаю под админом
    public async Task InitializeAsync() => _api = await factory.ClientAsAsync("dorohov@barberpro.ru");

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task List_ReturnsPageAndTotal()
    {
        var page = await _api.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?size=2&sort=id,asc");

        Assert.Equal(2, page!.Items.Count);
        Assert.Equal(1, page.Page);
        Assert.True(page.Total >= 5);
        Assert.Equal(1, page.Items[0].ClientId);
    }

    [Fact]
    public async Task List_SearchFindsClientByName()
    {
        var page = await _api.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?search=тихонов");

        // поиск идёт по настоящему ФИО, но админу оно приходит скрытым
        Assert.Single(page!.Items);
        Assert.Equal("Т*****в А. Э.", page.Items[0].DisplayName);
        Assert.Equal("tikhonov.ae@mail.ru", page.Items[0].Email);
    }

    [Fact]
    public async Task List_UnknownSortField_Returns400()
    {
        var response = await _api.GetAsync("/api/clients?sort=password");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_SecondPage_ContinuesFirst()
    {
        var first = await _api.GetFromJsonAsync<PagedResult<ServiceDto>>("/api/services?size=3&page=1&sort=id,asc");
        var second = await _api.GetFromJsonAsync<PagedResult<ServiceDto>>("/api/services?size=3&page=2&sort=id,asc");

        // вторая страница начинается сразу после первой, без повторов и пропусков
        Assert.Equal(2, second!.Page);
        Assert.Equal(first!.Total, second.Total);
        Assert.True(second.Items[0].ServiceId > first.Items[^1].ServiceId);
        Assert.Empty(first.Items.Select(s => s.ServiceId).Intersect(second.Items.Select(s => s.ServiceId)));
    }

    [Fact]
    public async Task List_SortDesc_AndHugePageSizeIsLimited()
    {
        var page = await _api.GetFromJsonAsync<PagedResult<ServiceDto>>("/api/services?size=100000&sort=id,desc");

        // больше 100 строк за раз не отдаю, чтобы одним запросом не выкачать всю таблицу
        Assert.Equal(100, page!.Size);
        Assert.Equal(page.Items.Select(s => s.ServiceId).OrderDescending(), page.Items.Select(s => s.ServiceId));
    }

    [Fact]
    public async Task List_FilterServicesByCategory()
    {
        var page = await _api.GetFromJsonAsync<PagedResult<ServiceDto>>("/api/services?category=Стрижки&size=100");

        Assert.NotEmpty(page!.Items);
        Assert.All(page.Items, s => Assert.Equal("Стрижки", s.Category));
    }

    [Fact]
    public async Task List_FilterVisitsByStatus()
    {
        var page = await _api.GetFromJsonAsync<PagedResult<VisitDto>>("/api/visits?status=completed&size=100");

        Assert.All(page!.Items, w => Assert.Equal("completed", w.Status));
        Assert.Contains(page.Items, w => w.VisitNumber == "ВЗ-2026-00003");
    }

    [Fact]
    public async Task Create_InvalidFields_Returns422WithFieldErrors()
    {
        var response = await _api.PostAsJsonAsync("/api/clients",
            new ClientSaveRequest { DisplayName = "", Phone = "123" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.True(error!.Errors!.ContainsKey("phone"));
        Assert.True(error.Errors.ContainsKey("displayName"));
    }

    [Fact]
    public async Task Create_ClientWithoutPhone_Returns422()
    {
        var response = await _api.PostAsJsonAsync("/api/clients",
            new ClientSaveRequest { DisplayName = "Орлов Пётр", Phone = "" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.True(error!.Errors!.ContainsKey("phone"));
    }

    [Fact]
    public async Task Create_DuplicatePhone_Returns409()
    {
        // +79262345678 уже есть у Юсуповой из тестовых данных
        var response = await _api.PostAsJsonAsync("/api/clients", new ClientSaveRequest
        {
            DisplayName = "Морозова Дубль",
            Phone = "+79262345678",
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("телефон", error!.Message);
    }

    [Fact]
    public async Task Trash_HidesClient_AndRestoreReturnsIt()
    {
        var created = await (await _api.PostAsJsonAsync("/api/clients", new ClientSaveRequest
        {
            DisplayName = "Корзинов Пётр",
            Phone = "+79990000013",
        })).Content.ReadFromJsonAsync<ClientDto>();
        var id = created!.ClientId;

        Assert.Equal(HttpStatusCode.NoContent, (await _api.DeleteAsync($"/api/clients/{id}")).StatusCode);
        var active = await _api.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?search=Корзинов");
        var trash = await _api.GetFromJsonAsync<PagedResult<ClientDto>>("/api/clients?search=Корзинов&deleted=true");
        Assert.Empty(active!.Items);
        Assert.Single(trash!.Items);

        Assert.Equal(HttpStatusCode.NoContent, (await _api.PostAsync($"/api/clients/{id}/restore", null)).StatusCode);
        var restored = await _api.GetFromJsonAsync<ClientDto>($"/api/clients/{id}");
        Assert.Null(restored!.DeletedAt);
    }

    [Fact]
    public async Task HardDelete_ClientWithAppointments_Returns409()
    {
        // у Новикова есть записи на приём и визиты
        var response = await _api.DeleteAsync("/api/clients/1?hard=true");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task HardDelete_UsedService_Returns409()
    {
        // «Мужская стрижка» уже входит в визиты
        var response = await _api.DeleteAsync("/api/services/1?hard=true");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task UpdateService_InvalidDuration_Returns422()
    {
        var response = await _api.PutAsJsonAsync("/api/services/1", new ServiceSaveRequest
        {
            Name = "Мужская стрижка",
            Category = "Стрижки",
            DurationMinutes = 5,
            Price = 1800,
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.True(error!.Errors!.ContainsKey("durationMinutes"));
    }

    [Fact]
    public async Task TrashLastAdmin_Returns409()
    {
        var response = await _api.DeleteAsync("/api/users/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task GetMissing_Returns404()
    {
        var response = await _api.GetAsync("/api/visits/9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task VisitDetails_HasServicesProductsAndInvoice()
    {
        var details = await _api.GetFromJsonAsync<VisitDetailsDto>("/api/visits/1");

        Assert.Equal("ВЗ-2026-00001", details!.Header.VisitNumber);
        Assert.NotEmpty(details.Services);
        Assert.NotEmpty(details.Products);
        Assert.NotEmpty(details.Invoices);
    }
}
