using System.ComponentModel.DataAnnotations;

namespace BarberPro.Shared;

// Заявка на запись с сайта. Оставить её можно без регистрации:
// администратор перезванивает, уточняет детали и оформляет запись.
public class BookingRequestSaveRequest
{
    [Required(ErrorMessage = "Укажите имя")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Имя: от 2 до 150 символов")]
    public string ClientName { get; set; } = "";

    [Required(ErrorMessage = "Укажите телефон")]
    [RegularExpression(@"^\+7[0-9]{10}$", ErrorMessage = "Телефон в формате +7XXXXXXXXXX")]
    public string Phone { get; set; } = "";

    [EmailAddress(ErrorMessage = "Некорректный email")]
    [StringLength(120, ErrorMessage = "Email: не больше 120 символов")]
    public string? Email { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Выберите услугу")]
    public int? ServiceId { get; set; }

    public int? BarberId { get; set; }

    [Required(ErrorMessage = "Выберите желаемые дату и время")]
    public DateTime? DesiredAt { get; set; }

    [StringLength(500, ErrorMessage = "Пожелания: не больше 500 символов")]
    public string? Comment { get; set; }
}

public record BookingRequestDto(
    int RequestId,
    [property: PersonalName] string ClientName,
    string Phone,
    string? Email,
    int? ServiceId,
    string? ServiceName,
    int? BarberId,
    [property: PersonalName] string? BarberName,
    DateTime DesiredAt,
    string? Comment,
    string Status,
    DateTime CreatedAt,
    DateTime? ProcessedAt,
    [property: PersonalName] string? ProcessedBy);

public class RequestStatusChange
{
    [Required(ErrorMessage = "Выберите статус")]
    [RegularExpression("^(new|processing|done|rejected)$", ErrorMessage = "Неизвестный статус заявки")]
    public string Status { get; set; } = "";

    [StringLength(255, ErrorMessage = "Комментарий: не больше 255 символов")]
    public string? Comment { get; set; }
}

// Проверка статуса визита без входа: номер визита + последние 4 цифры телефона.
public class VisitStatusQuery
{
    [Required(ErrorMessage = "Введите номер визита")]
    [RegularExpression(@"^[\sВвЗзVvZz-]*\d{4}[\s-]*\d{1,5}\s*$", ErrorMessage = "Номер визита выглядит так: ВЗ-2026-00012")]
    public string Number { get; set; } = "";

    [Required(ErrorMessage = "Введите 4 последние цифры телефона")]
    [RegularExpression("^[0-9]{4}$", ErrorMessage = "Нужны 4 цифры")]
    public string Phone { get; set; } = "";
}

// Наружу отдаю только этап и услугу: без ФИО, сумм и мастера.
public record VisitStatusDto(
    string Number,
    string Status,
    string Service,
    DateTime OpenedAt,
    DateTime? ClosedAt);

public static class VisitStages
{
    // Этапы визита в том порядке, как их видит клиент.
    public static readonly (string Status, string Name)[] Public =
    [
        ("new", "Ожидает мастера"),
        ("in_progress", "В работе"),
        ("completed", "Завершён"),
        ("paid", "Оплачен"),
    ];

    public static int IndexOf(string status) => Array.FindIndex(Public, s => s.Status == status);

    // ВЗ-2026-12 / вз 2026 00012 / 2026-00012 → ВЗ-2026-00012
    public static string? Normalize(string? number)
    {
        var digits = new string((number ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.Length < 5 || digits.Length > 9)
        {
            return null;
        }
        return $"ВЗ-{digits[..4]}-{digits[4..].PadLeft(5, '0')}";
    }
}

// Категории услуг на сайте.
public static class ServiceGroups
{
    public const string Haircuts = "Стрижки";

    public static readonly string[] All =
        ["Стрижки", "Борода и усы", "Окрашивание", "Комплексные услуги", "Детские стрижки"];
}
