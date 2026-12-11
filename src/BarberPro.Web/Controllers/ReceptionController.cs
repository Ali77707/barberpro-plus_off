using BarberPro.Shared;
using BarberPro.Web.Infrastructure;
using BarberPro.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Web.Controllers;

// Рабочее место администратора приёмной: заявки, записи, клиенты, приёмка.
// Карточка визита (услуги, товары, закрытие, оплата) — в VisitsController
[Authorize(Roles = RoleCodes.Receptionist)]
public class ReceptionController(ApiClient api) : SiteController
{
    // ---------- заявки с сайта ----------

    public async Task<IActionResult> Requests([FromQuery] StatusListQuery q)
    {
        ViewBag.Query = q;
        var all = await api.GetAsync<PagedResult<BookingRequestDto>>("/api/requests" + ListUrl.ToApiQuery(q));
        return View(all);
    }

    // взять в работу / оформлена / отклонена (для отклонения нужен комментарий — проверяет Api)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestStatus(int id, string status, string? comment, string? returnUrl)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/requests/{id}/status", new RequestStatusChange { Status = status, Comment = comment }),
            $"Заявка № {id}: «{Labels.Of(Labels.RequestStatuses, status)}»");
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction(nameof(Requests));
    }

    // ---------- записи ----------

    public async Task<IActionResult> Index([FromQuery] AppointmentListQuery q)
    {
        q.Sort ??= "slot,desc";
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<AppointmentDto>>("/api/appointments" + ListUrl.ToApiQuery(q)));
    }

    // подтвердить / отменить / неявка
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AppointmentStatus(int id, string status, string? returnUrl)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/appointments/{id}/status", new StatusRequest { Status = status }),
            $"Статус записи: «{Labels.Of(Labels.AppointmentStatuses, status)}»");
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction(nameof(Index));
    }

    // приёмка: клиент пришёл, открываем визит
    public async Task<IActionResult> Open(int id) =>
        View(new OpenPage { Appointment = await api.GetAsync<AppointmentDto>($"/api/appointments/{id}") });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(int id, [Bind(Prefix = "Form")] OpenVisitRequest form)
    {
        OpenedDto? opened = null;
        if (ModelState.IsValid && await TryApiAsync(async () => opened = await api.PostAsync<OpenedDto>($"/api/appointments/{id}/open", form), "Form"))
        {
            TempData["Success"] = "Визит открыт. Можно добавить услуги и товары, затем закрыть и принять оплату";
            return RedirectToAction("Details", "Visits", new { id = opened!.VisitId });
        }
        return View(new OpenPage { Appointment = await api.GetAsync<AppointmentDto>($"/api/appointments/{id}"), Form = form });
    }

    // ---------- клиенты ----------

    public async Task<IActionResult> Clients([FromQuery] ClientListQuery q)
    {
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<ClientDto>>("/api/clients" + ListUrl.ToApiQuery(q)));
    }

    // fromRequest — заявка с сайта: подставляю из неё имя, телефон и email
    public async Task<IActionResult> NewClient(int? fromRequest)
    {
        if (fromRequest is not { } id)
        {
            return View(new ClientSaveRequest());
        }
        var r = await api.GetAsync<BookingRequestDto>($"/api/requests/{id}");
        ViewData["FromRequest"] = r;
        return View(new ClientSaveRequest { DisplayName = r.ClientName, Phone = r.Phone, Email = r.Email });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NewClient(ClientSaveRequest form)
    {
        ClientDto? client = null;
        if (ModelState.IsValid && await TryApiAsync(async () => client = await api.PostAsync<ClientDto>("/api/clients", form)))
        {
            TempData["Success"] = "Клиент добавлен. Теперь можно записать его на приём";
            return RedirectToAction(nameof(Book), new { clientId = client!.ClientId });
        }
        return View(form);
    }

    // ---------- запись клиента на приём ----------

    public async Task<IActionResult> Book(int clientId, int? serviceId)
    {
        var form = new AppointmentSaveRequest
        {
            ClientId = clientId,
            ServiceId = serviceId ?? 0,
            SlotStart = HtmlHelpers.MoscowNow.AddMinutes(30 - HtmlHelpers.MoscowNow.Minute % 15),
        };
        return View(await BookPageAsync(clientId, form));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(int clientId, [Bind(Prefix = "Form")] AppointmentSaveRequest form)
    {
        form.ClientId = clientId;
        if (ModelState.IsValid && await TryApiAsync(() => api.PostAsync<AppointmentDto>("/api/appointments", form), "Form"))
        {
            TempData["Success"] = "Клиент записан, запись сразу подтверждена";
            return RedirectToAction(nameof(Index));
        }
        return View(await BookPageAsync(clientId, form));
    }

    // ---------- визиты ----------

    public async Task<IActionResult> Visits([FromQuery] VisitListQuery q)
    {
        q.Sort ??= "opened,desc";
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<VisitDto>>("/api/visits" + ListUrl.ToApiQuery(q)));
    }

    private async Task<BookPage> BookPageAsync(int clientId, AppointmentSaveRequest form) => new()
    {
        Client = await api.GetAsync<ClientDto>($"/api/clients/{clientId}"),
        Services = await api.AllAsync<ServiceDto>("/api/services?sort=name"),
        Barbers = await api.GetAsync<List<BarberDto>>("/api/barbers"),
        Form = form,
    };

    private record OpenedDto(int VisitId);
}
