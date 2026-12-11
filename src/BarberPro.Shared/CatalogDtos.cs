using System.ComponentModel.DataAnnotations;

namespace BarberPro.Shared;

// Справочник услуг барбершопа.
public record ServiceDto(
    int ServiceId,
    string Name,
    string Category,
    int DurationMinutes,
    decimal Price,
    string? Description,
    DateTime? DeletedAt);

public class ServiceSaveRequest
{
    [Required(ErrorMessage = "Укажите наименование")]
    [StringLength(150, ErrorMessage = "Наименование: не больше 150 символов")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Укажите категорию")]
    [StringLength(50, ErrorMessage = "Категория: не больше 50 символов")]
    public string Category { get; set; } = "";

    [Range(15, 240, ErrorMessage = "Длительность: от 15 до 240 минут")]
    public int DurationMinutes { get; set; } = 45;

    [Range(0, 1_000_000, ErrorMessage = "Цена: от 0 до 1 000 000")]
    public decimal Price { get; set; }

    [StringLength(500, ErrorMessage = "Описание: не больше 500 символов")]
    public string? Description { get; set; }
}

// Товары и расходные материалы барбершопа.
public record ProductDto(
    int ProductId,
    string Article,
    string Name,
    string Category,
    string Unit,
    decimal Price,
    int MinStock,
    DateTime? DeletedAt);

public class ProductSaveRequest
{
    public static readonly string[] Units = ["шт", "компл", "м", "кг", "л", "упак"];

    [Required(ErrorMessage = "Укажите артикул")]
    [RegularExpression(@"^[A-Za-z0-9._-]{3,50}$", ErrorMessage = "Артикул: 3–50 символов, латиница, цифры, . _ -")]
    public string Article { get; set; } = "";

    [Required(ErrorMessage = "Укажите наименование")]
    [StringLength(150, ErrorMessage = "Наименование: не больше 150 символов")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Укажите категорию")]
    [StringLength(50, ErrorMessage = "Категория: не больше 50 символов")]
    public string Category { get; set; } = "";

    [Required(ErrorMessage = "Укажите единицу измерения")]
    [RegularExpression("^(шт|компл|м|кг|л|упак)$", ErrorMessage = "Недопустимая единица измерения")]
    public string Unit { get; set; } = "шт";

    [Range(0, 10_000_000, ErrorMessage = "Цена: от 0 до 10 000 000")]
    public decimal Price { get; set; }

    [Range(0, 100_000, ErrorMessage = "Минимальный запас: от 0 до 100 000")]
    public int MinStock { get; set; }
}
