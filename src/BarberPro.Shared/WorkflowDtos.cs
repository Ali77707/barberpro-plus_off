using System.ComponentModel.DataAnnotations;

namespace BarberPro.Shared;

// Запросы рабочих операций: запись на приём, визит, оплата, склад.
// Ими пользуются сайт клиента и рабочие места сотрудников.

public class AppointmentSaveRequest
{
    // заполняет администратор приёмной; клиент записывается на себя, и это поле игнорируется
    public int ClientId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Выберите услугу")]
    public int ServiceId { get; set; }

    public int? BarberId { get; set; }

    [Required(ErrorMessage = "Укажите дату и время")]
    public DateTime? SlotStart { get; set; }

    [StringLength(500, ErrorMessage = "Пожелания: не больше 500 символов")]
    public string? ClientWishes { get; set; }

    // site | phone | walk_in — для записи, которую оформляет администратор приёмной
    [RegularExpression("^(site|phone|walk_in)$", ErrorMessage = "Неизвестный источник записи")]
    public string Source { get; set; } = "phone";
}

public class StatusRequest
{
    [Required(ErrorMessage = "Укажите статус")]
    public string Status { get; set; } = "";
}

// приёмка: администратор приёмной открывает визит, когда клиент пришёл
public class OpenVisitRequest
{
    [StringLength(500, ErrorMessage = "Заметка: не больше 500 символов")]
    public string? Notes { get; set; }
}

public class AssignBarberRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Выберите мастера")]
    public int BarberId { get; set; }
}

public class VisitServiceAddRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Выберите услугу")]
    public int ServiceId { get; set; }

    [Range(0.01, 1000, ErrorMessage = "Количество: от 0,01 до 1000")]
    public decimal Quantity { get; set; } = 1;

    [Range(0, 100, ErrorMessage = "Скидка: от 0 до 100 %")]
    public decimal DiscountPercent { get; set; }
}

public class VisitProductAddRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Выберите товар")]
    public int ProductId { get; set; }

    [Range(0.01, 10_000, ErrorMessage = "Количество: от 0,01 до 10 000")]
    public decimal Quantity { get; set; } = 1;

    [Range(0, 10_000_000, ErrorMessage = "Цена: от 0 до 10 000 000")]
    public decimal Price { get; set; }
}

public class PaymentSaveRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Выберите счёт")]
    public int InvoiceId { get; set; }

    [Range(0.01, 10_000_000, ErrorMessage = "Сумма: от 0,01 до 10 000 000")]
    public decimal Amount { get; set; }

    [RegularExpression("^(cash|card|online)$", ErrorMessage = "Неизвестный способ оплаты")]
    public string Method { get; set; } = "cash";

    public bool IsRefund { get; set; }
}

public class StockReceiptRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Выберите товар")]
    public int ProductId { get; set; }

    [Range(0.01, 100_000, ErrorMessage = "Количество: от 0,01 до 100 000")]
    public decimal Quantity { get; set; } = 1;

    [Required(ErrorMessage = "Укажите партию")]
    [StringLength(50, ErrorMessage = "Партия: не больше 50 символов")]
    public string Batch { get; set; } = "";

    [Required(ErrorMessage = "Укажите ячейку склада")]
    [RegularExpression("^[A-Z]-[0-9]{2}-[0-9]{2}$", ErrorMessage = "Ячейка в формате A-01-01 (стеллаж-полка-место)")]
    public string StorageCell { get; set; } = "";
}

public class StockIssueRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Выберите визит")]
    public int VisitId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Выберите товар")]
    public int ProductId { get; set; }

    [Required(ErrorMessage = "Выберите партию")]
    public string Batch { get; set; } = "";

    [Range(0.01, 100_000, ErrorMessage = "Количество: от 0,01 до 100 000")]
    public decimal Quantity { get; set; } = 1;
}

// товар, который включён в визит, но ещё не выдан со склада
public record ProductToIssueDto(
    int VisitId,
    string VisitNumber,
    string VisitStatus,
    int ProductId,
    string Article,
    string ProductName,
    string Unit,
    decimal Needed,
    decimal Issued)
{
    public decimal Remaining => Needed - Issued;
}

public record BarberDto(int UserId, [property: PersonalName] string FullName, int ActiveVisits);

// Кто и куда может перевести визит вручную. Этим пользуется Api для проверки
// и сайт, чтобы показывать только нужные кнопки.
public static class VisitRules
{
    public static readonly Dictionary<string, string[]> ReceptionistMoves = new()
    {
        ["new"] = ["in_progress", "cancelled"],
        ["in_progress"] = ["completed", "cancelled"],
        ["completed"] = [],
        ["paid"] = [],
        ["cancelled"] = [],
    };

    public static readonly Dictionary<string, string[]> BarberMoves = new()
    {
        ["new"] = ["in_progress"],
        ["in_progress"] = ["completed"],
    };

    // услуги и товары можно менять, пока визит не завершён
    public static readonly string[] EditableLines = ["new", "in_progress"];

    // клиенту, закупщику и админу статусы кнопками менять нельзя — для них пусто
    public static string[] MovesFor(string role, string status) => role switch
    {
        RoleCodes.Receptionist => ReceptionistMoves.GetValueOrDefault(status, []),
        RoleCodes.Barber => BarberMoves.GetValueOrDefault(status, []),
        _ => [],
    };
}
