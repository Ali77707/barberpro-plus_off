using System.Linq.Expressions;

using BarberPro.Api.Common;
using BarberPro.Api.Data;
using BarberPro.Api.Entities;
using BarberPro.Shared;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BarberPro.Api.Services;

// Заявки на запись с сайта без регистрации и проверка статуса визита
// по номеру визита и последним четырём цифрам телефона
public class RequestsService(AppDbContext db, CurrentUser me, IMemoryCache cache)
{
    // сколько неверных попыток даю на один номер визита и на сколько закрываю проверку
    public const int MaxStatusAttempts = 5;
    private static readonly TimeSpan StatusLock = TimeSpan.FromMinutes(15);
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");

    private static readonly Expression<Func<BookingRequest, BookingRequestDto>> ToDto = r => new BookingRequestDto(
        r.RequestId, r.ClientName, r.Phone, r.Email,
        r.ServiceId, r.Service != null ? r.Service.Name : null,
        r.BarberId, r.Barber != null ? r.Barber.FullName : null,
        r.DesiredAt, r.Comment, r.Status, r.CreatedAt, r.ProcessedAt,
        r.Processor != null ? r.Processor.FullName : null);

    private static readonly Dictionary<string, Expression<Func<BookingRequest, object?>>> Sort = new()
    {
        ["id"] = r => r.RequestId,
        ["created"] = r => r.CreatedAt,
        ["status"] = r => r.Status,
        ["name"] = r => r.ClientName,
        ["desired"] = r => r.DesiredAt,
    };

    public async Task<int> CreateAsync(BookingRequestSaveRequest r)
    {
        var desiredAt = CheckDesiredAt(r.DesiredAt!.Value, DateTime.UtcNow);
        if (r.ServiceId is { } serviceId && !await db.Services.AnyAsync(s => s.ServiceId == serviceId))
        {
            throw ApiException.Field(nameof(r.ServiceId), "Такой услуги нет в прайсе");
        }
        if (r.BarberId is { } barberId
            && !await db.Users.AnyAsync(u => u.UserId == barberId && u.Role!.Code == RoleCodes.Barber))
        {
            throw ApiException.Field(nameof(r.BarberId), "Такого барбера нет");
        }

        var request = new BookingRequest
        {
            ClientName = r.ClientName.Trim(),
            Phone = r.Phone,
            Email = string.IsNullOrWhiteSpace(r.Email) ? null : r.Email.Trim().ToLowerInvariant(),
            ServiceId = r.ServiceId,
            BarberId = r.BarberId,
            DesiredAt = desiredAt,
            Comment = Clean(r.Comment),
        };
        db.BookingRequests.Add(request);
        await db.SaveChangesAsync();
        return request.RequestId;
    }

    // время заявки приходит по Москве. Даю 5 минут на заполнение формы,
    // записаться можно не дальше чем на 90 дней вперёд
    public static DateTime CheckDesiredAt(DateTime desiredAt, DateTime nowUtc)
    {
        var at = desiredAt.Kind switch
        {
            DateTimeKind.Utc => desiredAt,
            DateTimeKind.Local => desiredAt.ToUniversalTime(),
            _ => TimeZoneInfo.ConvertTimeToUtc(desiredAt, Moscow),
        };
        if (at < nowUtc.AddMinutes(-5))
        {
            throw ApiException.Field(nameof(BookingRequestSaveRequest.DesiredAt), "Это время уже прошло");
        }
        if (at > nowUtc.AddDays(90))
        {
            throw ApiException.Field(nameof(BookingRequestSaveRequest.DesiredAt), "Записаться можно не дальше чем на 90 дней вперёд");
        }
        return at;
    }

    public Task<PagedResult<BookingRequestDto>> ListAsync(StatusListQuery q)
    {
        var query = db.BookingRequests.AsQueryable();
        if (!string.IsNullOrEmpty(q.Status))
        {
            query = query.Where(r => r.Status == q.Status);
        }
        if (q.Search.Like() is { } like)
        {
            query = query.Where(r => EF.Functions.ILike(r.ClientName, like) || EF.Functions.ILike(r.Phone, like)
                                     || (r.Service != null && EF.Functions.ILike(r.Service.Name, like)));
        }
        return query.SortBy(q.Sort, Sort, "created,desc").ToPagedAsync(q, ToDto);
    }

    public async Task<BookingRequestDto> GetAsync(int id) =>
        await db.BookingRequests.Where(r => r.RequestId == id).Select(ToDto).SingleOrDefaultAsync()
        ?? throw ApiException.NotFound("Заявка");

    // администратор приёмной взял заявку в работу, оформил запись или отклонил
    public async Task<BookingRequestDto> SetStatusAsync(int id, RequestStatusChange r)
    {
        var request = await db.BookingRequests.FindAsync(id) ?? throw ApiException.NotFound("Заявка");
        if (request.Status is "done" or "rejected")
        {
            throw ApiException.Conflict("Заявка уже закрыта");
        }
        if (r.Status == "rejected" && string.IsNullOrWhiteSpace(r.Comment))
        {
            throw ApiException.Field(nameof(r.Comment), "Напишите, почему заявка отклонена");
        }
        request.Status = r.Status;
        request.Comment = string.IsNullOrWhiteSpace(r.Comment) ? request.Comment : r.Comment.Trim();
        if (r.Status is "done" or "rejected")
        {
            request.ProcessedBy = me.RequiredId;
            request.ProcessedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
        return await GetAsync(id);
    }

    // Статус визита без входа. На неверные номер и телефон ответ одинаковый,
    // чтобы нельзя было понять, есть ли такой номер. После 5 ошибок номер закрываю на 15 минут
    public async Task<VisitStatusDto> StatusAsync(VisitStatusQuery q)
    {
        var number = VisitStages.Normalize(q.Number)
                     ?? throw ApiException.Field(nameof(q.Number), "Номер визита выглядит так: ВЗ-2026-00012");
        var key = "status-attempts:" + number;
        if (cache.TryGetValue(key, out int failed) && failed >= MaxStatusAttempts)
        {
            throw new ApiException(429, "Слишком много неверных попыток. Попробуйте через 15 минут или позвоните нам");
        }

        var found = await db.Visits
            .Where(w => w.VisitNumber == number && w.Appointment!.Client!.Phone.EndsWith(q.Phone))
            .Select(w => new VisitStatusDto(
                w.VisitNumber, w.Status, w.Appointment!.Service!.Name, w.OpenedAt, w.ClosedAt))
            .SingleOrDefaultAsync();
        if (found == null)
        {
            cache.Set(key, failed + 1, StatusLock);
            throw new ApiException(404, "Визит не найден. Проверьте номер визита и последние 4 цифры телефона");
        }
        cache.Remove(key);
        return found;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
