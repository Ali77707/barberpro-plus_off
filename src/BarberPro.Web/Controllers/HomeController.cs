using BarberPro.Shared;
using BarberPro.Web.Infrastructure;
using BarberPro.Web.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BarberPro.Web.Controllers;

// Главная для всех без входа: прайс, барберы, проверка статуса визита и заявка на запись
[AllowAnonymous]
public class HomeController(ApiClient api) : SiteController
{
    // service — услуга, которую выбрали в прайсе кнопкой «Записаться» (если JS выключен)
    public async Task<IActionResult> Index(int? service) =>
        View(await PageAsync(new HomePage { Request = new BookingRequestSaveRequest { ServiceId = service } }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SiteLimits.PublicForms)]
    public async Task<IActionResult> Status([Bind(Prefix = nameof(HomePage.StatusQuery))] VisitStatusQuery q)
    {
        VisitStatusDto? status = null;
        if (ModelState.IsValid)
        {
            await TryApiAsync(async () =>
                status = await api.GetAsync<VisitStatusDto>("/api/public/status" + ListUrl.ToApiQuery(q)),
                nameof(HomePage.StatusQuery));
        }
        var page = await PageAsync(new HomePage { StatusQuery = q, Posted = "status" });
        page.Status = status;
        return View(nameof(Index), page);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SiteLimits.PublicForms)]
    public async Task<IActionResult> RequestRepair([Bind(Prefix = nameof(HomePage.Request))] BookingRequestSaveRequest r)
    {
        // телефон пишут как попало («8 900 123-45-67»), а Api ждёт +7XXXXXXXXXX — привожу сам и проверяю заново
        r.Phone = NormalizePhone(r.Phone);
        ModelState.Clear();
        if (TryValidateModel(r, nameof(HomePage.Request))
            && await TryApiAsync(async () =>
            {
                var created = await api.PostAsync<Dictionary<string, int>>("/api/public/requests", r);
                TempData["RequestSent"] = $"Заявка № {created["requestId"]} отправлена. Администратор перезвонит на {r.Phone}, "
                                          + "уточнит услугу и подтвердит удобное время.";
            }, nameof(HomePage.Request)))
        {
            return Redirect(Url.Action(nameof(Index)) + "#request");
        }
        return View(nameof(Index), await PageAsync(new HomePage { Request = r, Posted = "request" }));
    }

    // сюда ведёт UseExceptionHandler, если что-то упало в самом сайте
    public IActionResult Error()
    {
        ViewData["Message"] = "Что-то пошло не так. Попробуйте ещё раз чуть позже.";
        return View("ApiError");
    }

    // прайс небольшой, беру его целиком и делю на группы прямо на странице
    private async Task<HomePage> PageAsync(HomePage page)
    {
        page.Services.AddRange(await api.AllAsync<ServiceDto>("/api/catalog/services?sort=name"));
        page.Barbers.AddRange(await api.GetAsync<List<BarberDto>>("/api/catalog/barbers"));
        return page;
    }

    public static string NormalizePhone(string? phone)
    {
        var digits = new string((phone ?? "").Where(char.IsAsciiDigit).ToArray());
        return digits.Length switch
        {
            11 when digits[0] is '7' or '8' => "+7" + digits[1..],
            10 => "+7" + digits,
            _ => phone?.Trim() ?? "",
        };
    }
}
