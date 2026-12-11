namespace BarberPro.Api.Entities;

// Справочник услуг барбершопа: стрижки, борода, окрашивание и т. д.
public class Service : ISoftDeletable
{
    public int ServiceId { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public string? Description { get; set; }
    public DateTime? DeletedAt { get; set; }

    public List<Appointment> Appointments { get; set; } = [];
}

// Товары и расходные материалы: средства для укладки, бритвы, расходники.
public class Product : ISoftDeletable
{
    public int ProductId { get; set; }
    public string Article { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Unit { get; set; } = "шт";
    public decimal Price { get; set; }
    public int MinStock { get; set; }
    public DateTime? DeletedAt { get; set; }
}
