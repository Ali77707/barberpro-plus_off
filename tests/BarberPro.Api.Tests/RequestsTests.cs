using System.Net;
using System.Net.Http.Json;

using BarberPro.Shared;

namespace BarberPro.Api.Tests;

// Заявка на запись с сайта без входа и проверка статуса визита по номеру и телефону
public class RequestsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static BookingRequestSaveRequest Request() => new()
    {
        ClientName = "Тестов Тест",
        Phone = "+79001234500",
        Email = "test@mail.ru",
        ServiceId = 1,
        DesiredAt = DateTime.Now.AddDays(3),
        Comment = "Удобно после 18:00",
    };

    [Fact]
    public async Task Guest_CreatesRequest_ReceptionistClosesIt()
    {
        var guest = factory.CreateClient();
        var created = await guest.PostAsJsonAsync("/api/public/requests", Request());
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<Dictionary<string, int>>())!["requestId"];

        var receptionist = await factory.ClientAsAsync("romanova@barberpro.ru");
        var list = await receptionist.GetFromJsonAsync<PagedResult<BookingRequestDto>>("/api/requests?status=new");
        var request = Assert.Single(list!.Items, r => r.RequestId == id);
        Assert.Equal("Мужская стрижка", request.ServiceName);

        // отклонить без причины нельзя
        var noReason = await receptionist.PostAsJsonAsync($"/api/requests/{id}/status", new RequestStatusChange { Status = "rejected" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);

        var done = await receptionist.PostAsJsonAsync($"/api/requests/{id}/status",
            new RequestStatusChange { Status = "done", Comment = "Клиент заведён, записан" });
        var dto = await done.Content.ReadFromJsonAsync<BookingRequestDto>();
        Assert.Equal("done", dto!.Status);
        Assert.NotNull(dto.ProcessedAt);
        Assert.Equal("Романова Ирина Павловна", dto.ProcessedBy);

        // закрытую заявку второй раз не закрыть
        var again = await receptionist.PostAsJsonAsync($"/api/requests/{id}/status", new RequestStatusChange { Status = "processing" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Request_ValidatesTimeAndPhone()
    {
        var guest = factory.CreateClient();
        var past = Request();
        past.DesiredAt = DateTime.Now.AddDays(-1);
        var response = await guest.PostAsJsonAsync("/api/public/requests", past);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.True(error!.Errors!.ContainsKey("desiredAt"));

        var badPhone = Request();
        badPhone.Phone = "8900";
        response = await guest.PostAsJsonAsync("/api/public/requests", badPhone);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Requests_ClientAndGuestCannotRead_AdminCannotProcess()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/requests")).StatusCode);
        var client = await factory.ClientAsAsync("tikhonov.ae@mail.ru");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/requests")).StatusCode);

        // админ БД заявки видит, но обрабатывает их администратор приёмной
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/requests")).StatusCode);
        var process = await admin.PostAsJsonAsync("/api/requests/1/status", new RequestStatusChange { Status = "processing" });
        Assert.Equal(HttpStatusCode.Forbidden, process.StatusCode);
    }

    [Fact]
    public async Task Status_ByNumberAndPhone()
    {
        var guest = factory.CreateClient();
        // ВЗ-2026-00002 из seed.sql: борода клиента с телефоном на ...5678, оплачен
        var status = await guest.GetFromJsonAsync<VisitStatusDto>("/api/public/status?number=вз 2026 2&phone=5678");
        Assert.Equal("ВЗ-2026-00002", status!.Number);
        Assert.Equal("paid", status.Status);
        Assert.Contains("бороды", status.Service);

        // верный номер, чужой телефон — ответ такой же, как на несуществующий номер
        var wrongPhone = await guest.GetAsync("/api/public/status?number=ВЗ-2026-00002&phone=0000");
        var noNumber = await guest.GetAsync("/api/public/status?number=ВЗ-2026-09999&phone=5678");
        Assert.Equal(HttpStatusCode.NotFound, wrongPhone.StatusCode);
        Assert.Equal(await noNumber.Content.ReadAsStringAsync(), await wrongPhone.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Status_LocksNumberAfterFiveMistakes()
    {
        var guest = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            var miss = await guest.GetAsync($"/api/public/status?number=ВЗ-2026-00004&phone=000{i}");
            Assert.Equal(HttpStatusCode.NotFound, miss.StatusCode);
        }
        // теперь даже верный телефон не поможет, пока не пройдёт 15 минут
        var locked = await guest.GetAsync("/api/public/status?number=ВЗ-2026-00004&phone=0101");
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
    }
}
