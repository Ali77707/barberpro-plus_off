using BarberPro.Api.Common;
using BarberPro.Api.Data;
using BarberPro.Shared;

using Microsoft.EntityFrameworkCore;

namespace BarberPro.Api.Services;

// Личный кабинет клиента. Всё, что тут отдаётся, относится только к его карточке клиента:
// чужие записи и визиты для него «не найдены» (404), а не «нет прав»,
// чтобы по номерам нельзя было угадать, что они существуют
public class MyService(AppDbContext db, CurrentUser current, BookingService booking, WorkflowService workflow, ClientsService clients)
{
    // Карточка клиента для текущей учётки. Первый раз ищу клиента с тем же email или
    // телефоном (его мог завести администратор приёмной, когда человек пришёл в барбершоп) и привязываю.
    // Не нашёл — завожу нового клиента процедурой sp_client_add
    public async Task<int> ClientIdAsync()
    {
        var userId = current.RequiredId;
        var linked = await db.Clients.IgnoreQueryFilters().Where(c => c.UserId == userId)
            .Select(c => new { c.ClientId, c.DeletedAt }).SingleOrDefaultAsync();
        if (linked != null)
        {
            return linked.DeletedAt == null
                ? linked.ClientId
                : throw ApiException.Conflict("Карточка клиента отключена. Обратитесь в барбершоп");
        }

        var user = await db.Users.SingleAsync(u => u.UserId == userId);
        var match = await db.Clients
            .Where(c => c.UserId == null && ((c.Email != null && c.Email.ToLower() == user.Email) || c.Phone == user.Phone))
            .OrderBy(c => c.ClientId)
            .FirstOrDefaultAsync();

        if (match == null)
        {
            if (user.Phone == null)
            {
                throw ApiException.Conflict("В учётной записи нет телефона. Обратитесь в барбершоп, чтобы его добавили");
            }
            var id = await db.CallAsync<int>("CALL sp_client_add(@name, @phone, @email, @birth, @notes, NULL)",
                ("name", user.FullName), ("phone", user.Phone), ("email", user.Email),
                ("birth", null), ("notes", null));
            match = await db.Clients.SingleAsync(c => c.ClientId == id);
        }

        match.UserId = userId;
        await db.SaveChangesAsync();
        return match.ClientId;
    }

    public async Task<ClientDto> ProfileAsync() => await clients.GetAsync(await ClientIdAsync());

    public async Task<ClientDto> UpdateProfileAsync(ClientSaveRequest r) =>
        await clients.UpdateAsync(await ClientIdAsync(), r);

    public async Task<PagedResult<AppointmentDto>> AppointmentsAsync(AppointmentListQuery q)
    {
        q.ClientId = await ClientIdAsync();
        return await booking.ListAppointmentsAsync(q);
    }

    public async Task<AppointmentDto> BookAsync(AppointmentSaveRequest r) =>
        await workflow.BookAsync(await ClientIdAsync(), r, byClient: true);

    public async Task CancelAppointmentAsync(int id)
    {
        var clientId = await ClientIdAsync();
        var appointment = await db.Appointments
                              .SingleOrDefaultAsync(c => c.AppointmentId == id && c.ClientId == clientId)
                          ?? throw ApiException.NotFound("Запись на приём");
        await workflow.CancelAppointmentAsync(appointment);
    }

    public async Task<PagedResult<VisitDto>> VisitsAsync(VisitListQuery q)
    {
        q.ClientId = await ClientIdAsync();
        q.BarberId = null;
        return await booking.ListVisitsAsync(q);
    }

    public async Task<VisitDetailsDto> VisitAsync(int id)
    {
        var details = await booking.GetVisitAsync(id);
        return details.Header.ClientId == await ClientIdAsync() ? details : throw ApiException.NotFound("Визит");
    }

    public async Task<ReviewDto> AddReviewAsync(int visitId, ReviewSaveRequest r)
    {
        await VisitAsync(visitId);
        return await workflow.AddReviewAsync(visitId, r);
    }
}
