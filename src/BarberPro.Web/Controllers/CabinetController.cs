using BarberPro.Shared;
using BarberPro.Web.Infrastructure;
using BarberPro.Web.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Web.Controllers;

// Личный кабинет клиента. Всё идёт через /api/my — Api сам отдаёт только данные этого клиента
[Authorize(Roles = RoleCodes.Client)]
public class CabinetController(ApiClient api) : SiteController
{
    public async Task<IActionResult> Index()
    {
        var profile = await api.GetAsync<ClientDto>("/api/my/profile");
        var appointments = await api.AllAsync<AppointmentDto>("/api/my/appointments?sort=slot");
        var visits = await api.AllAsync<VisitDto>("/api/my/visits?sort=opened,desc");
        return View(new CabinetHomePage
        {
            Profile = profile,
            // старые записи, на которые не пришли, тут не нужны — они есть во «Все записи»
            Upcoming = appointments.Where(c => c.Status is "booked" or "confirmed" && c.SlotEnd > DateTime.UtcNow).ToList(),
            Active = visits.Where(v => v.Status is "new" or "in_progress").ToList(),
            AwaitingReview = visits.Where(v => v.Status is "completed" or "paid").Take(5).ToList(),
            WithDebt = visits.Where(v => v.InvoiceStatus is "unpaid" or "partially_paid").ToList(),
        });
    }

    // ---------- записи на приём ----------

    public async Task<IActionResult> Appointments([FromQuery] AppointmentListQuery q)
    {
        q.Sort ??= "slot,desc";
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<AppointmentDto>>("/api/my/appointments" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Book(int? serviceId)
    {
        // по умолчанию — завтра в 10:00 по Москве
        var form = new AppointmentSaveRequest
        {
            ServiceId = serviceId ?? 0,
            SlotStart = HtmlHelpers.MoscowNow.Date.AddDays(1).AddHours(10),
        };
        return View(await BookPageAsync(form));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book([Bind(Prefix = "Form")] AppointmentSaveRequest form)
    {
        if (ModelState.IsValid && await TryApiAsync(() => api.PostAsync<AppointmentDto>("/api/my/appointments", form), "Form"))
        {
            TempData["Success"] = "Вы записаны. Администратор подтвердит запись, статус будет виден здесь";
            return RedirectToAction(nameof(Appointments));
        }
        return View(await BookPageAsync(form));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/my/appointments/{id}/cancel"), "Запись отменена");
        return RedirectToAction(nameof(Appointments));
    }

    // ---------- визиты ----------

    public async Task<IActionResult> Visits([FromQuery] VisitListQuery q)
    {
        q.Sort ??= "opened,desc";
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<VisitDto>>("/api/my/visits" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Visit(int id) =>
        View(new VisitPage
        {
            Visit = await api.GetAsync<VisitDetailsDto>($"/api/my/visits/{id}"),
            Mode = RoleCodes.Client,
        });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview(int id, [Bind(Prefix = "Review")] ReviewSaveRequest form)
    {
        if (ModelState.IsValid && await TryApiAsync(() => api.PostAsync<ReviewDto>($"/api/my/visits/{id}/reviews", form), "Review"))
        {
            TempData["Success"] = "Спасибо за отзыв!";
            return RedirectToAction(nameof(Visit), new { id });
        }
        return View(nameof(Visit), new VisitPage
        {
            Visit = await api.GetAsync<VisitDetailsDto>($"/api/my/visits/{id}"),
            Mode = RoleCodes.Client,
            Review = form,
        });
    }

    private async Task<BookPage> BookPageAsync(AppointmentSaveRequest form) => new()
    {
        Client = await api.GetAsync<ClientDto>("/api/my/profile"),
        Services = await api.AllAsync<ServiceDto>("/api/catalog/services?sort=name"),
        Barbers = await api.GetAsync<List<BarberDto>>("/api/catalog/barbers"),
        Form = form,
    };
}
