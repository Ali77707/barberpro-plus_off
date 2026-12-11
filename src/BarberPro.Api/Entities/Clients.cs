namespace BarberPro.Api.Entities;

// Карточка клиента барбершопа. Клиента может завести администратор приёмной или он появится
// автоматически при регистрации на сайте.
public class Client : ISoftDeletable
{
    public int ClientId { get; set; }
    public string DisplayName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    // учётка клиента на сайте (личный кабинет), может и не быть
    public int? UserId { get; set; }

    public List<Appointment> Appointments { get; set; } = [];
}
