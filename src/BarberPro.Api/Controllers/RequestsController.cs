using BarberPro.Api.Common;
using BarberPro.Api.Services;
using BarberPro.Shared;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BarberPro.Api.Controllers;

// Открытая часть для сайта: оставить заявку и узнать статус визита без входа
[ApiController]
[AllowAnonymous]
[Route("api/public")]
[EnableRateLimiting("public")]
public class PublicController(RequestsService requests) : ControllerBase
{
    [HttpPost("requests")]
    public async Task<object> Create(BookingRequestSaveRequest r) => new { requestId = await requests.CreateAsync(r) };

    [HttpGet("status")]
    public Task<VisitStatusDto> Status([FromQuery] VisitStatusQuery q) => requests.StatusAsync(q);
}

// Заявки видят администратор приёмной (обрабатывает) и админ (только смотрит)
[ApiController]
[Route("api/requests")]
public class RequestsController(RequestsService requests) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = Roles.AdminOrReceptionist)]
    public Task<PagedResult<BookingRequestDto>> List([FromQuery] StatusListQuery q) => requests.ListAsync(q);

    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.AdminOrReceptionist)]
    public Task<BookingRequestDto> Get(int id) => requests.GetAsync(id);

    [HttpPost("{id:int}/status")]
    [Authorize(Roles = Roles.Receptionist)]
    public Task<BookingRequestDto> SetStatus(int id, RequestStatusChange r) => requests.SetStatusAsync(id, r);
}
