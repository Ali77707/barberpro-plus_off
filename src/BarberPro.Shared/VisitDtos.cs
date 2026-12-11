namespace BarberPro.Shared;

// Запись клиента на приём. Услуга и мастер выбираются заранее,
// длительность слота берётся из справочника услуг.
public record AppointmentDto(
    int AppointmentId,
    int ClientId,
    [property: PersonalName] string ClientName,
    string Phone,
    int ServiceId,
    string ServiceName,
    int DurationMinutes,
    decimal Price,
    int? BarberId,
    [property: PersonalName] string? Barber,
    DateTime SlotStart,
    DateTime SlotEnd,
    string? ClientWishes,
    string Status,
    string Source,
    DateTime CreatedAt,
    int? VisitId);

// Строка списка визитов (из представления v_visits).
public record VisitDto(
    int VisitId,
    string VisitNumber,
    string Status,
    int ClientId,
    [property: PersonalName] string Client,
    string Phone,
    int? BarberId,
    [property: PersonalName] string? Barber,
    [property: PersonalName] string Receptionist,
    decimal TotalAmount,
    string? InvoiceNumber,
    string? InvoiceStatus,
    string ServicesSummary,
    DateTime OpenedAt,
    DateTime? ClosedAt);

public record VisitServiceDto(
    int VisitServiceId,
    int ServiceId,
    string ServiceName,
    decimal Quantity,
    decimal Price,
    decimal DiscountPercent,
    string Status)
{
    public decimal Total => Math.Round(Quantity * Price * (1 - DiscountPercent / 100), 2);
}

public record VisitProductDto(
    int VisitProductId,
    int ProductId,
    string Article,
    string ProductName,
    decimal Quantity,
    decimal Price,
    string Status)
{
    public decimal Total => Math.Round(Quantity * Price, 2);
}

// Карточка визита: шапка, услуги, товары, счета и отзывы.
public record VisitDetailsDto(
    VisitDto Header,
    AppointmentDto? Appointment,
    IReadOnlyList<VisitServiceDto> Services,
    IReadOnlyList<VisitProductDto> Products,
    IReadOnlyList<InvoiceDto> Invoices,
    IReadOnlyList<ReviewDto> Reviews);

public record ReviewDto(
    int ReviewId,
    int VisitId,
    string VisitNumber,
    [property: PersonalName] string ClientName,
    int Rating,
    string? Comment,
    string? Response,
    string Status,
    DateTime CreatedAt);

public class ReviewSaveRequest
{
    [System.ComponentModel.DataAnnotations.Range(1, 5, ErrorMessage = "Оценка — от 1 до 5")]
    public int Rating { get; set; } = 5;

    [System.ComponentModel.DataAnnotations.StringLength(1000, ErrorMessage = "Отзыв: не больше 1000 символов")]
    public string? Comment { get; set; }
}

public class ReviewResponseRequest
{
    [System.ComponentModel.DataAnnotations.StringLength(1000, ErrorMessage = "Ответ: не больше 1000 символов")]
    public string? Response { get; set; }

    // published или hidden
    public string? Status { get; set; }
}
