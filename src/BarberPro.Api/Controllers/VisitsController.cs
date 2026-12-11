using BarberPro.Api.Common;
using BarberPro.Api.Services;
using BarberPro.Shared;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Api.Controllers;

// Записи на приём, визиты и отзывы. Чтение доступно всем сотрудникам:
// операции (записать, открыть визит, закрыть, оплатить) — в WorkflowController
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api")]
public class VisitsController(BookingService booking) : ControllerBase
{
    [HttpGet("appointments")]
    public Task<PagedResult<AppointmentDto>> Appointments([FromQuery] AppointmentListQuery q) =>
        booking.ListAppointmentsAsync(q);

    [HttpGet("appointments/{id:int}")]
    public Task<AppointmentDto> Appointment(int id) => booking.GetAppointmentAsync(id);

    [HttpGet("visits")]
    public Task<PagedResult<VisitDto>> Visits([FromQuery] VisitListQuery q) => booking.ListVisitsAsync(q);

    [HttpGet("visits/{id:int}")]
    public Task<VisitDetailsDto> Visit(int id) => booking.GetVisitAsync(id);

    [HttpGet("reviews")]
    public Task<PagedResult<ReviewDto>> Reviews([FromQuery] StatusListQuery q) => booking.ListReviewsAsync(q);
}
