using BarberPro.Api.Common;
using BarberPro.Api.Services;
using BarberPro.Shared;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Api.Controllers;

// Рабочие операции сотрудников. Админ БД сюда не допущен: по заданию он
// операции только просматривает, а делают их администратор приёмной, барбер и закупщик
[ApiController]
[Route("api")]
public class WorkflowController(WorkflowService workflow) : ControllerBase
{
    // ---------- администратор приёмной: клиенты приходят и записываются ----------

    [HttpPost("appointments")]
    [Authorize(Roles = Roles.Receptionist)]
    public Task<AppointmentDto> Book(AppointmentSaveRequest r) => workflow.BookAsync(r.ClientId, r, byClient: false);

    [HttpPost("appointments/{id:int}/status")]
    [Authorize(Roles = Roles.Receptionist)]
    public async Task<IActionResult> AppointmentStatus(int id, StatusRequest r)
    {
        await workflow.SetAppointmentStatusAsync(id, r.Status);
        return NoContent();
    }

    // приёмка: клиент пришёл, администратор приёмной открывает визит — в ответе его id
    [HttpPost("appointments/{id:int}/open")]
    [Authorize(Roles = Roles.Receptionist)]
    public async Task<object> Open(int id, OpenVisitRequest r) => new { visitId = await workflow.OpenVisitAsync(id, r) };

    // ---------- визит: администратор приёмной и барбер ----------

    [HttpPost("visits/{id:int}/status")]
    [Authorize(Roles = Roles.ReceptionistOrBarber)]
    public Task<VisitDetailsDto> Status(int id, StatusRequest r) => workflow.ChangeStatusAsync(id, r.Status);

    [HttpPost("visits/{id:int}/assign")]
    [Authorize(Roles = Roles.Receptionist)]
    public Task<VisitDetailsDto> Assign(int id, AssignBarberRequest r) => workflow.AssignBarberAsync(id, r.BarberId);

    [HttpPost("visits/{id:int}/services")]
    [Authorize(Roles = Roles.ReceptionistOrBarber)]
    public Task<VisitDetailsDto> AddService(int id, VisitServiceAddRequest r) => workflow.AddServiceAsync(id, r);

    [HttpDelete("visits/{id:int}/services/{lineId:int}")]
    [Authorize(Roles = Roles.ReceptionistOrBarber)]
    public Task<VisitDetailsDto> RemoveService(int id, int lineId) => workflow.RemoveServiceAsync(id, lineId);

    [HttpPost("visits/{id:int}/products")]
    [Authorize(Roles = Roles.ReceptionistOrBarber)]
    public Task<VisitDetailsDto> AddProduct(int id, VisitProductAddRequest r) => workflow.AddProductAsync(id, r);

    [HttpDelete("visits/{id:int}/products/{lineId:int}")]
    [Authorize(Roles = Roles.ReceptionistOrBarber)]
    public Task<VisitDetailsDto> RemoveProduct(int id, int lineId) => workflow.RemoveProductAsync(id, lineId);

    [HttpPost("visits/{id:int}/close")]
    [Authorize(Roles = Roles.Receptionist)]
    public Task<VisitDetailsDto> Close(int id) => workflow.CloseAsync(id);

    [HttpPost("payments")]
    [Authorize(Roles = Roles.Receptionist)]
    public async Task<IActionResult> Pay(PaymentSaveRequest r)
    {
        await workflow.RegisterPaymentAsync(r);
        return NoContent();
    }

    [HttpGet("barbers")]
    [Authorize(Roles = Roles.Staff)]
    public Task<List<BarberDto>> Barbers() => workflow.BarbersAsync();

    // ---------- закупщик: склад ----------

    [HttpPost("stock/receipt")]
    [Authorize(Roles = Roles.Purchaser)]
    public async Task<IActionResult> Receive(StockReceiptRequest r)
    {
        await workflow.ReceiveAsync(r);
        return NoContent();
    }

    [HttpPost("stock/issue")]
    [Authorize(Roles = Roles.Purchaser)]
    public async Task<IActionResult> Issue(StockIssueRequest r)
    {
        await workflow.IssueAsync(r);
        return NoContent();
    }

    [HttpGet("stock/to-issue")]
    [Authorize(Roles = Roles.Staff)]
    public Task<List<ProductToIssueDto>> ToIssue() => workflow.ProductsToIssueAsync();

    [HttpGet("stock/batches")]
    [Authorize(Roles = Roles.Staff)]
    public Task<List<StockBalanceDto>> Batches(int productId) => workflow.BatchesAsync(productId);
}

// открытый прайс услуг и список барберов для главной страницы сайта, без входа
[ApiController]
[AllowAnonymous]
[Route("api/catalog")]
public class PublicCatalogController(CatalogService catalog, WorkflowService workflow) : ControllerBase
{
    [HttpGet("services")]
    public Task<PagedResult<ServiceDto>> Services([FromQuery] CatalogListQuery q)
    {
        // корзину наружу не показываю
        q.Deleted = false;
        return catalog.ListServicesAsync(q);
    }

    [HttpGet("barbers")]
    public Task<List<BarberDto>> Barbers() => workflow.BarbersAsync();
}
