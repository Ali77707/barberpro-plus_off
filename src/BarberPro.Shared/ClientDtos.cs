using System.ComponentModel.DataAnnotations;

namespace BarberPro.Shared;

public record ClientDto(
    int ClientId,
    [property: PersonalName] string DisplayName,
    string Phone,
    string? Email,
    DateOnly? BirthDate,
    string? Notes,
    DateTime CreatedAt,
    int VisitsCount,
    DateTime? DeletedAt);

public class ClientSaveRequest
{
    [Required(ErrorMessage = "Укажите имя клиента")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Имя: от 2 до 150 символов")]
    public string DisplayName { get; set; } = "";

    [Required(ErrorMessage = "Укажите телефон")]
    [RegularExpression(@"^\+7[0-9]{10}$", ErrorMessage = "Телефон в формате +7XXXXXXXXXX")]
    public string Phone { get; set; } = "";

    [EmailAddress(ErrorMessage = "Некорректный email")]
    [StringLength(120, ErrorMessage = "Email: не больше 120 символов")]
    public string? Email { get; set; }

    public DateOnly? BirthDate { get; set; }

    [StringLength(500, ErrorMessage = "Заметка: не больше 500 символов")]
    public string? Notes { get; set; }
}
