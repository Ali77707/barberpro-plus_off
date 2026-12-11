namespace BarberPro.Api.Entities;

public class Invoice
{
    public int InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = "";

    public int VisitId { get; set; }
    public Visit? Visit { get; set; }

    public decimal Amount { get; set; }

    // unpaid | partially_paid | paid | cancelled
    public string Status { get; set; } = "unpaid";

    public DateTime IssuedAt { get; set; }

    public List<Payment> Payments { get; set; } = [];
}

public class Payment
{
    public int PaymentId { get; set; }

    public int InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }

    public decimal Amount { get; set; }
    public string Method { get; set; } = "";

    // возврат денег клиенту — тоже платёж, но со знаком минус в отчётах
    public bool IsRefund { get; set; }

    public DateTime PaidAt { get; set; }
}

public class StockMove
{
    public int StockMoveId { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int? VisitId { get; set; }
    public Visit? Visit { get; set; }

    // receipt | reserve | issue | return | write_off
    public string MoveType { get; set; } = "";

    public decimal Quantity { get; set; }
    public string Batch { get; set; } = "";
    public string? StorageCell { get; set; }

    public int PerformedBy { get; set; }
    public User? Performer { get; set; }

    public DateTime MovedAt { get; set; }
}
