using BarberPro.Api.Common;
using BarberPro.Api.Services;
using BarberPro.Shared;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Api.Controllers;

// личный кабинет клиента: только его карточка, записи, визиты и отзывы
[ApiController]
[Authorize(Roles = Roles.Client)]
[Route("api/my")]
public class MyController(MyService my) : ControllerBase
{
    [HttpGet("profile")]
    public Task<ClientDto> Profile() => my.ProfileAsync();

    [HttpPut("profile")]
    public Task<ClientDto> UpdateProfile(ClientSaveRequest r) => my.UpdateProfileAsync(r);

    [HttpGet("appointments")]
    public Task<PagedResult<AppointmentDto>> Appointments([FromQuery] AppointmentListQuery q) =>
        my.AppointmentsAsync(q);

    [HttpPost("appointments")]
    public Task<AppointmentDto> Book(AppointmentSaveRequest r) => my.BookAsync(r);

    [HttpPost("appointments/{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        await my.CancelAppointmentAsync(id);
        return NoContent();
    }

    [HttpGet("visits")]
    public Task<PagedResult<VisitDto>> Visits([FromQuery] VisitListQuery q) => my.VisitsAsync(q);

    [HttpGet("visits/{id:int}")]
    public Task<VisitDetailsDto> Visit(int id) => my.VisitAsync(id);

    [HttpPost("visits/{id:int}/reviews")]
    public Task<ReviewDto> AddReview(int id, ReviewSaveRequest r) => my.AddReviewAsync(id, r);
}
