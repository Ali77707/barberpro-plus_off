namespace BarberPro.Api.Entities;

// Запись клиента на приём. Клиент, услуга и мастер выбираются заранее,
// длительность слота и цена фиксируются на момент записи.
public class Appointment
{
    public int AppointmentId { get; set; }

    public int ClientId { get; set; }
    public Client? Client { get; set; }

    public int ServiceId { get; set; }
    public Service? Service { get; set; }

    public int? BarberId { get; set; }
    public User? Barber { get; set; }

    public int? ReceptionistId { get; set; }
    public User? Receptionist { get; set; }

    public DateTime SlotStart { get; set; }
    public DateTime SlotEnd { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }

    public string? ClientWishes { get; set; }

    // booked | confirmed | arrived | completed | cancelled | no_show
    public string Status { get; set; } = "booked";

    // site | phone | walk_in
    public string Source { get; set; } = "site";

    public DateTime CreatedAt { get; set; }

    public Visit? Visit { get; set; }
}

// Визит в барбершоп: открывается администратором приёмной, когда клиент пришёл.
public class Visit
{
    public int VisitId { get; set; }
    public string VisitNumber { get; set; } = "";

    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }

    public int ReceptionistId { get; set; }
    public User? Receptionist { get; set; }

    public int? BarberId { get; set; }
    public User? Barber { get; set; }

    // new | in_progress | completed | paid | cancelled
    public string Status { get; set; } = "new";

    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public List<VisitService> Services { get; set; } = [];
    public List<VisitProduct> Products { get; set; } = [];
}

// Услуга, оказанная в рамках визита. Цена фиксируется в момент добавления.
public class VisitService
{
    public int VisitServiceId { get; set; }

    public int VisitId { get; set; }
    public Visit? Visit { get; set; }

    public int ServiceId { get; set; }
    public Service? Service { get; set; }

    public decimal Quantity { get; set; } = 1;
    public decimal Price { get; set; }
    public decimal DiscountPercent { get; set; }

    // planned | done | cancelled
    public string Status { get; set; } = "planned";
}

// Товар (средство, расходник), использованный или проданный в рамках визита.
public class VisitProduct
{
    public int VisitProductId { get; set; }

    public int VisitId { get; set; }
    public Visit? Visit { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public string? Batch { get; set; }

    // planned | issued
    public string Status { get; set; } = "planned";
}

// Отзыв клиента о визите: оценка 1–5, текст и ответ барбершопа.
public class Review
{
    public int ReviewId { get; set; }

    public int VisitId { get; set; }
    public Visit? Visit { get; set; }

    public int Rating { get; set; } = 5;
    public string? Comment { get; set; }
    public string? Response { get; set; }

    // published | hidden
    public string Status { get; set; } = "published";

    public DateTime CreatedAt { get; set; }
}
