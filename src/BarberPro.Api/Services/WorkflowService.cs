using BarberPro.Api.Common;
using BarberPro.Api.Data;
using BarberPro.Api.Entities;
using BarberPro.Shared;

using Microsoft.EntityFrameworkCore;

namespace BarberPro.Api.Services;

// Рабочие операции сотрудников и клиента: запись, визит, оплата, склад, отзывы.
// Главные проверки (переходы статусов, остатки, переплата) уже сидят в триггерах и
// процедурах БД. Тут я добавляю то, что база не знает: кто какую кнопку может нажать
public class WorkflowService(AppDbContext db, CurrentUser current, BookingService booking)
{
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");

    // ---------- записи ----------

    // клиент записывается сам (статус «записан»), администратор приёмной — сразу «подтверждён»
    public async Task<AppointmentDto> BookAsync(int clientId, AppointmentSaveRequest r, bool byClient)
    {
        if (!await db.Clients.AnyAsync(c => c.ClientId == clientId))
        {
            throw ApiException.Field(nameof(r.ClientId), "Такого клиента нет");
        }
        if (!await db.Services.AnyAsync(s => s.ServiceId == r.ServiceId))
        {
            throw ApiException.Field(nameof(r.ServiceId), "Такой услуги нет в прайсе");
        }
        if (r.BarberId is { } barberId && !await db.Users.AnyAsync(u => u.UserId == barberId && u.Role!.Code == RoleCodes.Barber))
        {
            throw ApiException.Field(nameof(r.BarberId), "Такого барбера нет");
        }

        var service = await db.Services.SingleAsync(s => s.ServiceId == r.ServiceId);
        var start = CheckSlot(r.SlotStart!.Value, DateTime.UtcNow);
        var end = start.AddMinutes(service.DurationMinutes);

        if (r.BarberId is { } id && await HasOverlapAsync(id, start, end, null))
        {
            throw ApiException.Conflict("У выбранного барбера это время уже занято");
        }

        var appointment = new Appointment
        {
            ClientId = clientId,
            ServiceId = service.ServiceId,
            BarberId = r.BarberId,
            ReceptionistId = byClient ? null : current.RequiredId,
            SlotStart = start,
            SlotEnd = end,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            ClientWishes = Clean(r.ClientWishes),
            Status = byClient ? "booked" : "confirmed",
            Source = byClient ? "site" : r.Source,
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return await booking.GetAppointmentAsync(appointment.AppointmentId);
    }

    // администратор приёмной подтверждает запись или отмечает отмену / неявку
    public async Task SetAppointmentStatusAsync(int id, string status)
    {
        var c = await db.Appointments.SingleOrDefaultAsync(x => x.AppointmentId == id) ?? throw ApiException.NotFound("Запись на приём");
        var allowed = c.Status switch
        {
            "booked" => new[] { "confirmed", "arrived", "cancelled", "no_show" },
            "confirmed" => ["arrived", "cancelled", "no_show"],
            _ => [],
        };
        if (!allowed.Contains(status))
        {
            throw ApiException.Conflict(
                $"Запись в статусе «{Labels.Of(Labels.AppointmentStatuses, c.Status)}» нельзя перевести в «{Labels.Of(Labels.AppointmentStatuses, status)}»");
        }
        c.Status = status;
        // в подтверждённой записи должен быть администратор приёмной (так требует ограничение в базе)
        c.ReceptionistId ??= current.RequiredId;
        await db.SaveChangesAsync();
    }

    // отмена своей записи клиентом
    public async Task CancelAppointmentAsync(Appointment c)
    {
        if (c.Status is not ("booked" or "confirmed"))
        {
            throw ApiException.Conflict("Эту запись уже нельзя отменить");
        }
        c.Status = "cancelled";
        await db.SaveChangesAsync();
    }

    // приёмка: администратор приёмной открывает визит процедурой БД
    public async Task<int> OpenVisitAsync(int appointmentId, OpenVisitRequest r)
    {
        _ = r; // заметка администратора приёмной хранится в пожеланиях клиента
        return await db.CallAsync<int>("CALL sp_open_visit(@appointment, @receptionist, NULL)",
            ("appointment", appointmentId), ("receptionist", current.RequiredId));
    }

    // ---------- визит ----------

    public async Task<VisitDetailsDto> ChangeStatusAsync(int id, string status)
    {
        var w = await LoadAsync(id);
        if (!VisitRules.MovesFor(current.Role!, w.Status).Contains(status))
        {
            throw ApiException.Conflict(
                $"Вы не можете перевести визит из «{Labels.Of(Labels.VisitStatuses, w.Status)}» " +
                $"в «{Labels.Of(Labels.VisitStatuses, status)}»");
        }
        w.Status = status;
        await db.SaveChangesAsync();
        return await booking.GetVisitAsync(id);
    }

    public async Task<VisitDetailsDto> AssignBarberAsync(int id, int barberId)
    {
        await LoadAsync(id);
        if (!await db.Users.AnyAsync(u => u.UserId == barberId && u.Role!.Code == RoleCodes.Barber))
        {
            throw ApiException.Field(nameof(AssignBarberRequest.BarberId), "Такого барбера нет");
        }
        await db.CallAsync<object>("CALL sp_assign_barber(@visit, @barber)", ("visit", id), ("barber", barberId));
        return await booking.GetVisitAsync(id);
    }

    public async Task<VisitDetailsDto> AddServiceAsync(int id, VisitServiceAddRequest r)
    {
        var w = await LoadForEditAsync(id);
        var service = await db.Services.SingleOrDefaultAsync(s => s.ServiceId == r.ServiceId)
                      ?? throw ApiException.Field(nameof(r.ServiceId), "Такой услуги нет в справочнике");
        if (await db.VisitServices.AnyAsync(s => s.VisitId == w.VisitId && s.ServiceId == r.ServiceId))
        {
            throw ApiException.Field(nameof(r.ServiceId), "Эта услуга уже добавлена в визит");
        }
        db.VisitServices.Add(new VisitService
        {
            VisitId = w.VisitId,
            ServiceId = r.ServiceId,
            Quantity = r.Quantity,
            Price = service.Price,
            DiscountPercent = r.DiscountPercent,
            Status = "planned",
        });
        await db.SaveChangesAsync();
        return await booking.GetVisitAsync(id);
    }

    public async Task<VisitDetailsDto> AddProductAsync(int id, VisitProductAddRequest r)
    {
        var w = await LoadForEditAsync(id);
        if (!await db.Products.AnyAsync(p => p.ProductId == r.ProductId))
        {
            throw ApiException.Field(nameof(r.ProductId), "Такого товара нет в справочнике");
        }
        db.VisitProducts.Add(new VisitProduct
        {
            VisitId = w.VisitId,
            ProductId = r.ProductId,
            Quantity = r.Quantity,
            Price = r.Price,
            Batch = "",
            Status = "planned",
        });
        await db.SaveChangesAsync();
        return await booking.GetVisitAsync(id);
    }

    // убрать можно только позицию, которую ещё не выдали со склада
    public async Task<VisitDetailsDto> RemoveServiceAsync(int id, int lineId)
    {
        await LoadForEditAsync(id);
        var removed = await db.VisitServices
            .Where(s => s.VisitServiceId == lineId && s.VisitId == id && s.Status == "planned")
            .ExecuteDeleteAsync();
        if (removed == 0)
        {
            throw ApiException.Conflict("Удалить можно только запланированную услугу");
        }
        return await booking.GetVisitAsync(id);
    }

    public async Task<VisitDetailsDto> RemoveProductAsync(int id, int lineId)
    {
        await LoadForEditAsync(id);
        var removed = await db.VisitProducts
            .Where(p => p.VisitProductId == lineId && p.VisitId == id && p.Status == "planned")
            .ExecuteDeleteAsync();
        if (removed == 0)
        {
            throw ApiException.Conflict("Удалить можно только ещё не выданный товар");
        }
        return await booking.GetVisitAsync(id);
    }

    // закрытие: процедура проверит сумму и выставит счёт
    public async Task<VisitDetailsDto> CloseAsync(int id)
    {
        await LoadAsync(id);
        await db.CallAsync<object>("CALL sp_close_visit(@visit)", ("visit", id));
        return await booking.GetVisitAsync(id);
    }

    public async Task RegisterPaymentAsync(PaymentSaveRequest r) =>
        await db.CallAsync<object>("CALL sp_register_payment(@invoice, @amount, @method, @refund)",
            ("invoice", r.InvoiceId), ("amount", r.Amount), ("method", r.Method), ("refund", r.IsRefund));

    public Task<List<BarberDto>> BarbersAsync() =>
        db.Users.Where(u => u.Role!.Code == RoleCodes.Barber && !u.IsBlocked)
            .OrderBy(u => u.FullName)
            .Select(u => new BarberDto(u.UserId, u.FullName,
                db.Visits.Count(w => w.BarberId == u.UserId && (w.Status == "new" || w.Status == "in_progress"))))
            .ToListAsync();

    // ---------- отзывы ----------

    public async Task<ReviewDto> AddReviewAsync(int visitId, ReviewSaveRequest r)
    {
        var visit = await db.Visits.SingleOrDefaultAsync(v => v.VisitId == visitId) ?? throw ApiException.NotFound("Визит");
        if (visit.Status is not ("completed" or "paid"))
        {
            throw ApiException.Conflict("Отзыв можно оставить только по завершённому визиту");
        }
        if (await db.Reviews.AnyAsync(x => x.VisitId == visitId))
        {
            throw ApiException.Conflict("По этому визиту отзыв уже оставлен");
        }
        var review = new Review
        {
            VisitId = visitId,
            Rating = r.Rating,
            Comment = Clean(r.Comment),
            Status = "published",
        };
        db.Reviews.Add(review);
        await db.SaveChangesAsync();
        return await ReviewDtoAsync(review.ReviewId);
    }

    public async Task<ReviewDto> RespondReviewAsync(int reviewId, ReviewResponseRequest r)
    {
        var review = await db.Reviews.SingleOrDefaultAsync(x => x.ReviewId == reviewId) ?? throw ApiException.NotFound("Отзыв");
        review.Response = Clean(r.Response) ?? review.Response;
        if (!string.IsNullOrEmpty(r.Status))
        {
            if (r.Status is not ("published" or "hidden"))
            {
                throw ApiException.Field(nameof(r.Status), "Статус отзыва: published или hidden");
            }
            review.Status = r.Status;
        }
        await db.SaveChangesAsync();
        return (await booking.ListReviewsAsync(new StatusListQuery { Size = 1 }))
            .Items.First(x => x.ReviewId == reviewId);
    }

    private Task<ReviewDto> ReviewDtoAsync(int id) =>
        db.Reviews.Where(x => x.ReviewId == id)
            .Select(r => new ReviewDto(r.ReviewId, r.VisitId, r.Visit!.VisitNumber,
                r.Visit.Appointment!.Client!.DisplayName, r.Rating, r.Comment, r.Response, r.Status, r.CreatedAt))
            .SingleAsync();

    // ---------- склад ----------

    // приход партии на склад (роль закупщика проверит и триггер)
    public async Task ReceiveAsync(StockReceiptRequest r)
    {
        if (!await db.Products.AnyAsync(p => p.ProductId == r.ProductId))
        {
            throw ApiException.Field(nameof(r.ProductId), "Такого товара нет в справочнике");
        }
        db.StockMoves.Add(new StockMove
        {
            ProductId = r.ProductId,
            MoveType = "receipt",
            Quantity = r.Quantity,
            Batch = r.Batch.Trim(),
            StorageCell = r.StorageCell.Trim(),
            PerformedBy = current.RequiredId,
        });
        await db.SaveChangesAsync();
    }

    // выдача в работу: остаток и наличие товара в визите проверяет триггер склада
    public async Task IssueAsync(StockIssueRequest r) =>
        await db.CallAsync<object>("CALL sp_issue_product(@visit, @product, @batch, @qty, @user)",
            ("visit", r.VisitId), ("product", r.ProductId), ("batch", r.Batch), ("qty", r.Quantity), ("user", current.RequiredId));

    // что барберам ещё нужно выдать: товары из визитов минус уже выданное
    public async Task<List<ProductToIssueDto>> ProductsToIssueAsync()
    {
        string[] active = ["new", "in_progress"];
        var needed = await db.VisitProducts
            .Where(p => active.Contains(p.Visit!.Status))
            .GroupBy(p => new { p.VisitId, p.Visit!.VisitNumber, p.Visit.Status, p.ProductId, p.Product!.Article, p.Product.Name, p.Product.Unit })
            .Select(g => new { g.Key, Needed = g.Sum(x => x.Quantity) })
            .ToListAsync();

        var ids = needed.Select(n => n.Key.VisitId).Distinct().ToList();
        var issued = await db.StockMoves
            .Where(m => m.VisitId != null && ids.Contains(m.VisitId.Value) && (m.MoveType == "issue" || m.MoveType == "return"))
            .GroupBy(m => new { m.VisitId, m.ProductId })
            .Select(g => new { g.Key.VisitId, g.Key.ProductId, Qty = g.Sum(m => m.MoveType == "issue" ? m.Quantity : -m.Quantity) })
            .ToListAsync();

        return needed
            .Select(n => new ProductToIssueDto(n.Key.VisitId, n.Key.VisitNumber, n.Key.Status, n.Key.ProductId,
                n.Key.Article, n.Key.Name, n.Key.Unit, n.Needed,
                issued.Where(i => i.VisitId == n.Key.VisitId && i.ProductId == n.Key.ProductId).Sum(i => i.Qty)))
            .Where(x => x.Remaining > 0)
            .OrderBy(x => x.VisitNumber)
            .ToList();
    }

    // партии товара с остатком — для выпадающего списка при выдаче
    public Task<List<StockBalanceDto>> BatchesAsync(int productId) =>
        db.StockBalance.Where(b => b.ProductId == productId && b.OnHand > 0)
            .OrderBy(b => b.Batch)
            .Select(b => new StockBalanceDto(b.ProductId, b.Article, b.Name, b.Batch, b.StorageCell, b.OnHand, b.Reserved, b.Available))
            .ToListAsync();

    // ---------- помощники ----------

    // барбер работает только со своими визитами
    private async Task<Visit> LoadAsync(int id)
    {
        var w = await db.Visits.SingleOrDefaultAsync(x => x.VisitId == id) ?? throw ApiException.NotFound("Визит");
        if (current.Role == RoleCodes.Barber && w.BarberId != current.Id)
        {
            throw new ApiException(403, "Это визит другого барбера");
        }
        return w;
    }

    private async Task<Visit> LoadForEditAsync(int id)
    {
        var w = await LoadAsync(id);
        if (!VisitRules.EditableLines.Contains(w.Status))
        {
            throw ApiException.Conflict($"В статусе «{Labels.Of(Labels.VisitStatuses, w.Status)}» услуги и товары уже не меняют");
        }
        return w;
    }

    private Task<bool> HasOverlapAsync(int barberId, DateTime start, DateTime end, int? exceptId) =>
        db.Appointments.AnyAsync(a => a.BarberId == barberId && a.AppointmentId != exceptId
            && a.Status != "cancelled" && a.Status != "no_show"
            && a.SlotStart < end && start < a.SlotEnd);

    // время записи приходит по Москве. Проверяю, что оно не в прошлом (5 минут даю на
    // заполнение формы) и не дальше 90 дней. Возвращаю уже в UTC.
    // «Сейчас» передаю параметром, чтобы правило можно было проверить тестом без базы
    public static DateTime CheckSlot(DateTime slotStart, DateTime nowUtc)
    {
        var start = MoscowToUtc(slotStart);
        if (start < nowUtc.AddMinutes(-5))
        {
            throw ApiException.Field(nameof(AppointmentSaveRequest.SlotStart), "Это время уже прошло");
        }
        if (start > nowUtc.AddDays(90))
        {
            throw ApiException.Field(nameof(AppointmentSaveRequest.SlotStart), "Записаться можно не дальше чем на 90 дней вперёд");
        }
        return start;
    }

    private static DateTime MoscowToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => TimeZoneInfo.ConvertTimeToUtc(value, Moscow),
    };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
