using BarberPro.Admin.Infrastructure;
using BarberPro.Shared;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Admin.Controllers;

// Разделы «только просмотр»: у админа нет прав менять визиты, деньги и склад.
// Это решают сотрудники в своих рабочих местах на сайте

public class HomeController(ApiClient api, StatsClient stats) : AdminController
{
    // главная: цифры и графики от сервиса статистики + последние визиты из Api
    public async Task<IActionResult> Index(int months = 12)
    {
        ViewBag.Months = months;
        ViewBag.Recent = await api.GetAsync<PagedResult<VisitDto>>("/api/visits?size=5&sort=opened,desc");
        return View(await stats.DashboardAsync(months));
    }

    [AllowAnonymous]
    public IActionResult Error() => View("ApiError");
}

// безопасность: входы, неудачные попытки, доступ без прав и подозрительные IP
public class SecurityController(ApiClient api, StatsClient stats) : AdminController
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Events = await api.GetAsync<PagedResult<AuditEntryDto>>("/api/audit?security=true&size=15");
        return View(await stats.DashboardAsync(1));
    }
}

// заявки с сайта: админ только смотрит, обрабатывает их администратор приёмной на сайте
public class RequestsController(ApiClient api) : AdminController
{
    public async Task<IActionResult> Index([FromQuery] StatusListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<BookingRequestDto>>("/api/requests" + ListUrl.ToApiQuery(q)));
    }
}

public class AppointmentsController(ApiClient api) : AdminController
{
    public async Task<IActionResult> Index([FromQuery] AppointmentListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<AppointmentDto>>("/api/appointments" + ListUrl.ToApiQuery(q)));
    }
}

public class VisitsController(ApiClient api) : AdminController
{
    public async Task<IActionResult> Index([FromQuery] VisitListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<VisitDto>>("/api/visits" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Details(int id) =>
        View(await api.GetAsync<VisitDetailsDto>($"/api/visits/{id}"));
}

public class ReportsController(ApiClient api, StatsClient stats) : AdminController
{
    public async Task<IActionResult> Stock([FromQuery] ListQuery q)
    {
        ViewBag.Query = q;
        ViewBag.BelowMin = (await stats.DashboardAsync(1)).ProductsBelowMin;
        return View(await api.GetAsync<PagedResult<StockBalanceDto>>("/api/stock" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> StockMoves([FromQuery] StockMoveListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<StockMoveDto>>("/api/stock-moves" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Invoices([FromQuery] StatusListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<InvoiceDto>>("/api/invoices" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Payments([FromQuery] ListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<PaymentDto>>("/api/payments" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Reviews([FromQuery] StatusListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<ReviewDto>>("/api/reviews" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Audit([FromQuery] AuditListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<AuditEntryDto>>("/api/audit" + ListUrl.ToApiQuery(q)));
    }
}
