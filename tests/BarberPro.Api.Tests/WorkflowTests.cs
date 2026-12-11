using System.Net;
using System.Net.Http.Json;

using BarberPro.Shared;

namespace BarberPro.Api.Tests;

// Весь путь визита через Api, как его пройдут люди на сайте:
// клиент записался → администратор приёмной принял → добавил услуги и товар →
// закупщик выдал товар → барбер сделал → закрытие, счёт и оплата
public class WorkflowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task FullVisit_FromBookingToPayment()
    {
        var client = await factory.ClientAsAsync("tikhonov.ae@mail.ru");
        var receptionist = await factory.ClientAsAsync("romanova@barberpro.ru");
        var purchaser = await factory.ClientAsAsync("zaharov@barberpro.ru");
        var barber = await factory.ClientAsAsync("gumerov@barberpro.ru");

        // клиент: своя карточка привязана по email, записывается на стрижку
        var profile = await client.GetFromJsonAsync<ClientDto>("/api/my/profile");
        Assert.Equal("tikhonov.ae@mail.ru", profile!.Email);
        var appointment = await Ok<AppointmentDto>(await client.PostAsJsonAsync("/api/my/appointments", new AppointmentSaveRequest
        {
            ServiceId = 1,
            BarberId = 5,
            SlotStart = DateTime.Now.AddDays(1),
            ClientWishes = "Без пробора",
        }));
        Assert.Equal("booked", appointment.Status);

        // администратор приёмной: подтверждает запись, открывает визит и добавляет услуги и товар
        await Ok(await receptionist.PostAsJsonAsync($"/api/appointments/{appointment.AppointmentId}/status", new StatusRequest { Status = "confirmed" }));
        var opened = await Ok<OpenedDto>(await receptionist.PostAsJsonAsync($"/api/appointments/{appointment.AppointmentId}/open",
            new OpenVisitRequest { Notes = "Клиент пришёл" }));
        var id = opened.VisitId;
        await Ok(await receptionist.PostAsJsonAsync($"/api/visits/{id}/services", new VisitServiceAddRequest { ServiceId = 1 }));
        await Ok(await receptionist.PostAsJsonAsync($"/api/visits/{id}/services", new VisitServiceAddRequest { ServiceId = 12 }));
        var visit = await Ok<VisitDetailsDto>(await receptionist.PostAsJsonAsync($"/api/visits/{id}/products",
            new VisitProductAddRequest { ProductId = 1, Quantity = 1, Price = 900 }));
        Assert.Equal("new", visit.Header.Status);
        Assert.Equal(2, visit.Services.Count);

        // администратор приёмной назначает барбера
        var gumerov = (await receptionist.GetFromJsonAsync<List<BarberDto>>("/api/barbers"))!
            .Single(m => m.FullName.StartsWith("Гумеров"));
        visit = await Ok<VisitDetailsDto>(await receptionist.PostAsJsonAsync($"/api/visits/{id}/assign",
            new AssignBarberRequest { BarberId = gumerov.UserId }));
        Assert.Equal(gumerov.UserId, visit.Header.BarberId);

        // закупщик: товар в списке «к выдаче», приходует партию и выдаёт
        var toIssue = (await purchaser.GetFromJsonAsync<List<ProductToIssueDto>>("/api/stock/to-issue"))!;
        Assert.Contains(toIssue, p => p.VisitId == id && p.ProductId == 1 && p.Remaining == 1);
        await Ok(await purchaser.PostAsJsonAsync("/api/stock/receipt", new StockReceiptRequest
        {
            ProductId = 1,
            Quantity = 5,
            Batch = "TEST-B1",
            StorageCell = "A-01-03",
        }));
        var batches = (await purchaser.GetFromJsonAsync<List<StockBalanceDto>>("/api/stock/batches?productId=1"))!;
        Assert.Contains(batches, b => b.Batch == "TEST-B1" && b.OnHand == 5);
        await Ok(await purchaser.PostAsJsonAsync("/api/stock/issue", new StockIssueRequest
        {
            VisitId = id,
            ProductId = 1,
            Batch = "TEST-B1",
            Quantity = 1,
        }));
        Assert.DoesNotContain((await purchaser.GetFromJsonAsync<List<ProductToIssueDto>>("/api/stock/to-issue"))!, p => p.VisitId == id);

        // барбер: берёт визит в работу
        visit = await Ok<VisitDetailsDto>(await barber.PostAsJsonAsync($"/api/visits/{id}/status", new StatusRequest { Status = "in_progress" }));
        Assert.Equal("in_progress", visit.Header.Status);

        // администратор приёмной закрывает визит — появляется счёт; клиент платит в кассе
        visit = await Ok<VisitDetailsDto>(await receptionist.PostAsync($"/api/visits/{id}/close", null));
        Assert.Equal("completed", visit.Header.Status);
        var invoice = visit.Invoices.Single();
        await Ok(await receptionist.PostAsJsonAsync("/api/payments", new PaymentSaveRequest
        {
            InvoiceId = invoice.InvoiceId,
            Amount = invoice.Amount,
            Method = "cash",
        }));

        // клиент видит закрытый и оплаченный визит у себя в кабинете
        var mine = await client.GetFromJsonAsync<VisitDetailsDto>($"/api/my/visits/{id}");
        Assert.Equal("paid", mine!.Header.Status);
        Assert.Equal("paid", mine.Invoices.Single().Status);
    }

    [Fact]
    public async Task Client_CannotSeeSomeoneElsesVisit()
    {
        // визит №1 из тестовых данных принадлежит Тихонову
        var yusupova = await factory.ClientAsAsync("yusupova.ka@yandex.ru");

        Assert.Equal(HttpStatusCode.NotFound, (await yusupova.GetAsync("/api/my/visits/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await yusupova.GetAsync("/api/visits/1")).StatusCode);
    }

    [Fact]
    public async Task Barber_CannotTouchOtherBarbersVisit_AndAdminCannotOperate()
    {
        var admin = await factory.ClientAsAsync("dorohov@barberpro.ru");
        var danilov = await factory.ClientAsAsync("danilov@barberpro.ru");
        var visits = await admin.GetFromJsonAsync<PagedResult<VisitDto>>("/api/visits?size=100");
        var foreign = visits!.Items.First(w => w.BarberId != null && w.Barber != null && !w.Barber.StartsWith("П"));

        var response = await danilov.PostAsJsonAsync($"/api/visits/{foreign.VisitId}/status", new StatusRequest { Status = "in_progress" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        // админ БД операции только смотрит
        var adminTry = await admin.PostAsync($"/api/visits/{foreign.VisitId}/close", null);
        Assert.Equal(HttpStatusCode.Forbidden, adminTry.StatusCode);
    }

    [Fact]
    public async Task Booking_InThePast_Returns422OnField()
    {
        var client = await factory.ClientAsAsync("tikhonov.ae@mail.ru");

        var response = await client.PostAsJsonAsync("/api/my/appointments", new AppointmentSaveRequest
        {
            ServiceId = 1,
            SlotStart = DateTime.Now.AddDays(-1),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.True(error!.Errors!.ContainsKey("slotStart"));
    }

    [Fact]
    public async Task PublicCatalog_OpenWithoutLogin()
    {
        var services = await factory.CreateClient().GetFromJsonAsync<PagedResult<ServiceDto>>("/api/catalog/services");

        Assert.NotEmpty(services!.Items);
    }

    private record OpenedDto(int VisitId);

    private static async Task Ok(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            Assert.Fail($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
    }

    private static async Task<T> Ok<T>(HttpResponseMessage response)
    {
        await Ok(response);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
