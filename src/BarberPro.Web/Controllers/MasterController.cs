using BarberPro.Shared;
using BarberPro.Web.Infrastructure;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Web.Controllers;

// Рабочее место барбера: список своих визитов. Сама карточка — в VisitsController
[Authorize(Roles = RoleCodes.Barber)]
public class BarberController(ApiClient api) : SiteController
{
    public async Task<IActionResult> Index([FromQuery] VisitListQuery q)
    {
        // барбер видит только свои: id беру из cookie, а не из адреса
        q.BarberId = UserId;
        q.Sort ??= "opened,desc";
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<VisitDto>>("/api/visits" + ListUrl.ToApiQuery(q)));
    }
}
