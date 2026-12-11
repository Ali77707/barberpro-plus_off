namespace BarberPro.Api.Entities;

// Заявка на запись с сайта (без регистрации). Администратор перезванивает,
// оформляет запись, а заявку отмечает «Оформлена» или «Отклонена».
public class BookingRequest
{
    public int RequestId { get; set; }

    public string ClientName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }

    public int? ServiceId { get; set; }
    public Service? Service { get; set; }

    public int? BarberId { get; set; }
    public User? Barber { get; set; }

    public DateTime DesiredAt { get; set; }
    public string? Comment { get; set; }

    // new | processing | done | rejected
    public string Status { get; set; } = "new";

    public DateTime CreatedAt { get; set; }
    public int? ProcessedBy { get; set; }
    public User? Processor { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
