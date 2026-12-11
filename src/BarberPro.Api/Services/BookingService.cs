using System.Linq.Expressions;

using BarberPro.Api.Common;
using BarberPro.Api.Data;
using BarberPro.Api.Entities;
using BarberPro.Shared;

using Microsoft.EntityFrameworkCore;

namespace BarberPro.Api.Services;

// Записи на приём, визиты и отзывы — чтение (операции в WorkflowService).
// Везде IgnoreQueryFilters(): история должна показываться целиком,
// даже если клиент, услуга или сотрудник уже лежат в корзине
public class BookingService(AppDbContext db)
{
    private static readonly Expression<Func<Appointment, AppointmentDto>> AppointmentToDto = c => new AppointmentDto(
        c.AppointmentId, c.ClientId, c.Client!.DisplayName, c.Client.Phone,
        c.ServiceId, c.Service!.Name, c.DurationMinutes, c.Price,
        c.BarberId, c.Barber != null ? c.Barber.FullName : null,
        c.SlotStart, c.SlotEnd, c.ClientWishes, c.Status, c.Source, c.CreatedAt,
        c.Visit != null ? c.Visit.VisitId : null);

    private static readonly Expression<Func<VisitView, VisitDto>> VisitToDto = w => new VisitDto(
        w.VisitId, w.VisitNumber, w.Status, w.ClientId, w.Client, w.Phone, w.BarberId, w.Barber,
        w.Receptionist, w.TotalAmount, w.InvoiceNumber, w.InvoiceStatus, w.ServicesSummary,
        w.OpenedAt, w.ClosedAt);

    private static readonly Expression<Func<Review, ReviewDto>> ReviewToDto = r => new ReviewDto(
        r.ReviewId, r.VisitId, r.Visit!.VisitNumber, r.Visit.Appointment!.Client!.DisplayName,
        r.Rating, r.Comment, r.Response, r.Status, r.CreatedAt);

    private static readonly Dictionary<string, Expression<Func<Appointment, object?>>> AppointmentSort = new()
    {
        ["id"] = c => c.AppointmentId,
        ["slot"] = c => c.SlotStart,
        ["status"] = c => c.Status,
        ["client"] = c => c.Client!.DisplayName,
    };

    private static readonly Dictionary<string, Expression<Func<VisitView, object?>>> VisitSort = new()
    {
        ["id"] = w => w.VisitId,
        ["number"] = w => w.VisitNumber,
        ["opened"] = w => w.OpenedAt,
        ["status"] = w => w.Status,
        ["client"] = w => w.Client,
        ["total"] = w => w.TotalAmount,
    };

    private static readonly Dictionary<string, Expression<Func<Review, object?>>> ReviewSort = new()
    {
        ["id"] = w => w.ReviewId,
        ["created"] = w => w.CreatedAt,
        ["rating"] = w => w.Rating,
        ["status"] = w => w.Status,
    };

    public Task<PagedResult<AppointmentDto>> ListAppointmentsAsync(AppointmentListQuery q)
    {
        var query = db.Appointments.IgnoreQueryFilters();
        if (q.ClientId != null)
        {
            query = query.Where(c => c.ClientId == q.ClientId);
        }
        if (q.BarberId != null)
        {
            query = query.Where(c => c.BarberId == q.BarberId);
        }
        if (!string.IsNullOrEmpty(q.Source))
        {
            query = query.Where(c => c.Source == q.Source);
        }
        if (q.Search.Like() is { } like)
        {
            query = query.Where(c => EF.Functions.ILike(c.Client!.DisplayName, like)
                                     || EF.Functions.ILike(c.Client.Phone, like)
                                     || EF.Functions.ILike(c.Service!.Name, like));
        }
        if (!string.IsNullOrEmpty(q.Status))
        {
            query = query.Where(c => c.Status == q.Status);
        }
        return query.SortBy(q.Sort, AppointmentSort, "slot,desc").ToPagedAsync(q, AppointmentToDto);
    }

    public async Task<AppointmentDto> GetAppointmentAsync(int id) =>
        await db.Appointments.IgnoreQueryFilters().Where(c => c.AppointmentId == id).Select(AppointmentToDto).SingleOrDefaultAsync()
        ?? throw ApiException.NotFound("Запись на приём");

    // список визитов беру из представления v_visits: там уже клиент, мастер и сумма
    public Task<PagedResult<VisitDto>> ListVisitsAsync(VisitListQuery q)
    {
        var query = db.VisitsView.AsQueryable();
        if (q.Search.Like() is { } like)
        {
            query = query.Where(w => EF.Functions.ILike(w.VisitNumber, like) || EF.Functions.ILike(w.Client, like)
                                     || EF.Functions.ILike(w.Phone, like));
        }
        if (!string.IsNullOrEmpty(q.Status))
        {
            query = query.Where(w => w.Status == q.Status);
        }
        if (q.BarberId != null)
        {
            query = query.Where(w => w.BarberId == q.BarberId);
        }
        if (q.ClientId != null)
        {
            query = query.Where(w => w.ClientId == q.ClientId);
        }
        return query.SortBy(q.Sort, VisitSort, "opened,desc").ToPagedAsync(q, VisitToDto);
    }

    public async Task<VisitDetailsDto> GetVisitAsync(int id)
    {
        var header = await db.VisitsView.Where(w => w.VisitId == id).Select(VisitToDto).SingleOrDefaultAsync()
                     ?? throw ApiException.NotFound("Визит");
        var appointmentId = await db.Visits.Where(w => w.VisitId == id).Select(w => w.AppointmentId).SingleAsync();

        var services = await db.VisitServices.IgnoreQueryFilters().Where(s => s.VisitId == id)
            .OrderBy(s => s.VisitServiceId)
            .Select(s => new VisitServiceDto(s.VisitServiceId, s.ServiceId, s.Service!.Name,
                s.Quantity, s.Price, s.DiscountPercent, s.Status))
            .ToListAsync();

        var products = await db.VisitProducts.IgnoreQueryFilters().Where(p => p.VisitId == id)
            .OrderBy(p => p.VisitProductId)
            .Select(p => new VisitProductDto(p.VisitProductId, p.ProductId, p.Product!.Article,
                p.Product.Name, p.Quantity, p.Price, p.Status))
            .ToListAsync();

        var invoices = await db.InvoicesView.Where(i => i.VisitNumber == header.VisitNumber)
            .OrderBy(i => i.IssuedAt).Select(FinanceService.InvoiceToDto).ToListAsync();

        var reviews = await db.Reviews.Where(w => w.VisitId == id)
            .OrderBy(w => w.CreatedAt).Select(ReviewToDto).ToListAsync();

        return new VisitDetailsDto(header, await GetAppointmentAsync(appointmentId), services, products, invoices, reviews);
    }

    public Task<PagedResult<ReviewDto>> ListReviewsAsync(StatusListQuery q)
    {
        var query = db.Reviews.AsQueryable();
        if (q.Search.Like() is { } like)
        {
            query = query.Where(w => (w.Comment != null && EF.Functions.ILike(w.Comment, like))
                                     || EF.Functions.ILike(w.Visit!.VisitNumber, like)
                                     || EF.Functions.ILike(w.Visit.Appointment!.Client!.DisplayName, like));
        }
        if (!string.IsNullOrEmpty(q.Status))
        {
            query = query.Where(w => w.Status == q.Status);
        }
        return query.SortBy(q.Sort, ReviewSort, "created,desc").ToPagedAsync(q, ReviewToDto);
    }
}
