using BarberPro.Shared;
using BarberPro.Web.Infrastructure;
using BarberPro.Web.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Web.Controllers;

// Карточка визита для сотрудников. Администратор приёмной добавляет услуги и товары,
// назначает барбера, закрывает визит и принимает оплату; барбер работает только со своими.
// Что кому можно, всё равно проверяет Api — тут я просто не показываю лишние кнопки
[Authorize(Roles = RoleCodes.Receptionist + "," + RoleCodes.Barber)]
public class VisitsController(ApiClient api) : SiteController
{
    public async Task<IActionResult> Details(int id)
    {
        var visit = await api.GetAsync<VisitDetailsDto>($"/api/visits/{id}");
        var canAct = Role != RoleCodes.Barber || visit.Header.BarberId == UserId;
        var linesEditable = canAct && VisitRules.EditableLines.Contains(visit.Header.Status);
        return View(new VisitPage
        {
            Visit = visit,
            Mode = Role,
            CanAct = canAct,
            // справочники для формы нужны, только пока услуги и товары можно менять
            Services = linesEditable ? await api.AllAsync<ServiceDto>("/api/services?sort=name") : [],
            Products = linesEditable ? await api.AllAsync<ProductDto>("/api/products?sort=name") : [],
            Barbers = Role == RoleCodes.Receptionist ? await api.GetAsync<List<BarberDto>>("/api/barbers") : [],
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(int id, string status)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/visits/{id}/status", new StatusRequest { Status = status }),
            $"Статус: {Labels.Of(Labels.VisitStatuses, status)}");
        return Back(id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddService(int id, VisitServiceAddRequest form)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/visits/{id}/services", form), "Услуга добавлена в визит");
        return Back(id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddProduct(int id, VisitProductAddRequest form)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/visits/{id}/products", form), "Товар добавлен в визит");
        return Back(id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveService(int id, int lineId)
    {
        await RunAndNotifyAsync(() => api.DeleteAsync($"/api/visits/{id}/services/{lineId}"), "Услуга убрана из визита");
        return Back(id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveProduct(int id, int lineId)
    {
        await RunAndNotifyAsync(() => api.DeleteAsync($"/api/visits/{id}/products/{lineId}"), "Товар убран из визита");
        return Back(id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, AssignBarberRequest form)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/visits/{id}/assign", form), "Барбер назначен");
        return Back(id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id)
    {
        await RunAndNotifyAsync(() => api.PostAsync($"/api/visits/{id}/close"),
            "Визит закрыт, счёт выставлен");
        return Back(id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, PaymentSaveRequest form)
    {
        await RunAndNotifyAsync(() => api.PostAsync("/api/payments", form),
            $"Оплата {HtmlHelpers.Money(form.Amount)} принята");
        return Back(id);
    }

    private RedirectToActionResult Back(int id) => RedirectToAction(nameof(Details), new { id });
}
