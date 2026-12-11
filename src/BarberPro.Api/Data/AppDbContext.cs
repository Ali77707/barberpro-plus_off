using BarberPro.Api.Entities;

using Microsoft.EntityFrameworkCore;

namespace BarberPro.Api.Data;

// Таблицы создаёт первая миграция из SQL-скриптов (там же процедуры и триггеры),
// а здесь я описываю ту же схему кодом. Имена ключей, индексов и проверок
// совпадают со скриптом, чтобы следующие миграции не пытались их пересоздать.
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<VisitService> VisitServices => Set<VisitService>();
    public DbSet<VisitProduct> VisitProducts => Set<VisitProduct>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<StockMove> StockMoves => Set<StockMove>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<BookingRequest> BookingRequests => Set<BookingRequest>();

    // представления
    public DbSet<VisitView> VisitsView => Set<VisitView>();
    public DbSet<InvoiceView> InvoicesView => Set<InvoiceView>();
    public DbSet<StockBalanceView> StockBalance => Set<StockBalanceView>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<VisitView>().HasNoKey().ToView("v_visits");
        b.Entity<InvoiceView>().HasNoKey().ToView("v_invoices");
        b.Entity<StockBalanceView>().HasNoKey().ToView("v_stock_balance");

        // корзина: удалённые записи не видны в обычных запросах.
        // Чтобы их увидеть (корзина, восстановление), пишу IgnoreQueryFilters()
        b.Entity<User>().HasQueryFilter(x => x.DeletedAt == null);
        b.Entity<Client>().HasQueryFilter(x => x.DeletedAt == null);
        b.Entity<Service>().HasQueryFilter(x => x.DeletedAt == null);
        b.Entity<Product>().HasQueryFilter(x => x.DeletedAt == null);

        b.Entity<Role>(e =>
        {
            e.ToTable("roles", t => t.HasCheckConstraint("ck_roles_code", "code ~ '^[a-z_]{3,20}$'"));
            e.HasKey(x => x.RoleId);
            e.Property(x => x.RoleId).UseIdentityAlwaysColumn();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Name).HasMaxLength(50);
            e.HasIndex(x => x.Code, "uq_roles_code").IsUnique();
            e.HasIndex(x => x.Name, "uq_roles_name").IsUnique();
        });

        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).UseIdentityAlwaysColumn();
            e.Property(x => x.FullName).HasMaxLength(150);
            e.Property(x => x.Email).HasMaxLength(120);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.PasswordHash).HasMaxLength(255);
            e.Property(x => x.Settings).HasDefaultValueSql("'{}'");
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.Property(x => x.BlockReason).HasMaxLength(200);
            e.HasIndex(x => x.Email, "uq_users_email").IsUnique();
            e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId)
                .HasConstraintName("fk_users_role").OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AuditEntry>(e =>
        {
            e.ToTable("audit_log");
            e.HasKey(x => x.AuditId);
            e.Property(x => x.AuditId).UseIdentityAlwaysColumn();
            e.Property(x => x.Action).HasMaxLength(50);
            e.Property(x => x.ObjectTable).HasMaxLength(50);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.Property(x => x.UserAgent).HasMaxLength(255);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .HasConstraintName("fk_audit_user").OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Client>(e =>
        {
            e.ToTable("clients");
            e.HasKey(x => x.ClientId);
            e.Property(x => x.ClientId).UseIdentityAlwaysColumn();
            e.Property(x => x.DisplayName).HasMaxLength(150);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(120);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => x.Phone, "uq_clients_phone").IsUnique();
            e.HasIndex(x => x.UserId, "uq_clients_user").IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
                .HasConstraintName("fk_clients_user").OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Service>(e =>
        {
            e.ToTable("services", t =>
            {
                t.HasCheckConstraint("ck_services_duration", "duration_minutes BETWEEN 15 AND 240");
                t.HasCheckConstraint("ck_services_price", "price >= 0");
            });
            e.HasKey(x => x.ServiceId);
            e.Property(x => x.ServiceId).UseIdentityAlwaysColumn();
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => new { x.Name, x.Category }, "uq_services_name").IsUnique();
        });

        b.Entity<Product>(e =>
        {
            e.ToTable("products", t => t.HasCheckConstraint("ck_products_min_stock", "min_stock >= 0"));
            e.HasKey(x => x.ProductId);
            e.Property(x => x.ProductId).UseIdentityAlwaysColumn();
            e.Property(x => x.Article).HasMaxLength(50);
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Unit).HasMaxLength(10).HasDefaultValue("шт");
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.HasIndex(x => x.Article, "uq_products_article").IsUnique();
        });

        b.Entity<Appointment>(e =>
        {
            e.ToTable("appointments", t => t.HasCheckConstraint("ck_appointments_slot", "slot_end > slot_start"));
            e.HasKey(x => x.AppointmentId);
            e.Property(x => x.AppointmentId).UseIdentityAlwaysColumn();
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.Property(x => x.ClientWishes).HasMaxLength(500);
            e.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("booked");
            e.Property(x => x.Source).HasMaxLength(10).HasDefaultValue("site");
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.Client).WithMany(x => x.Appointments).HasForeignKey(x => x.ClientId)
                .HasConstraintName("fk_appointments_client").OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Service).WithMany(x => x.Appointments).HasForeignKey(x => x.ServiceId)
                .HasConstraintName("fk_appointments_service").OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Barber).WithMany().HasForeignKey(x => x.BarberId)
                .HasConstraintName("fk_appointments_barber").OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Receptionist).WithMany().HasForeignKey(x => x.ReceptionistId)
                .HasConstraintName("fk_appointments_receptionist").OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Visit>(e =>
        {
            e.ToTable("visits", t => t.HasCheckConstraint("ck_visits_dates", "closed_at IS NULL OR closed_at >= opened_at"));
            e.HasKey(x => x.VisitId);
            e.Property(x => x.VisitId).UseIdentityAlwaysColumn();
            e.Property(x => x.VisitNumber).HasMaxLength(30);
            e.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("new");
            e.Property(x => x.OpenedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => x.VisitNumber, "uq_visits_number").IsUnique();
            // связь 1:1 с записью на приём
            e.HasOne(x => x.Appointment).WithOne(x => x.Visit).HasForeignKey<Visit>(x => x.AppointmentId)
                .HasConstraintName("fk_visits_appointment").OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.AppointmentId, "uq_visits_appointment").IsUnique();
            e.HasOne(x => x.Receptionist).WithMany().HasForeignKey(x => x.ReceptionistId)
                .HasConstraintName("fk_visits_receptionist").OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Barber).WithMany().HasForeignKey(x => x.BarberId)
                .HasConstraintName("fk_visits_barber").OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<VisitService>(e =>
        {
            e.ToTable("visit_services", t =>
            {
                t.HasCheckConstraint("ck_vs_quantity", "quantity > 0");
                t.HasCheckConstraint("ck_vs_discount", "discount_percent BETWEEN 0 AND 100");
            });
            e.HasKey(x => x.VisitServiceId);
            e.Property(x => x.VisitServiceId).UseIdentityAlwaysColumn();
            e.Property(x => x.Quantity).HasPrecision(10, 2).HasDefaultValue(1m);
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.Property(x => x.DiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m);
            e.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("planned");
            e.HasIndex(x => new { x.VisitId, x.ServiceId }, "uq_vs_line").IsUnique();
            e.HasOne(x => x.Visit).WithMany(x => x.Services).HasForeignKey(x => x.VisitId)
                .HasConstraintName("fk_vs_visit").OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId)
                .HasConstraintName("fk_vs_service").OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<VisitProduct>(e =>
        {
            e.ToTable("visit_products", t =>
            {
                t.HasCheckConstraint("ck_vp_quantity", "quantity > 0");
                t.HasCheckConstraint("ck_vp_price", "price >= 0");
            });
            e.HasKey(x => x.VisitProductId);
            e.Property(x => x.VisitProductId).UseIdentityAlwaysColumn();
            e.Property(x => x.Quantity).HasPrecision(10, 2);
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.Property(x => x.Batch).HasMaxLength(50).HasDefaultValue("");
            e.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("planned");
            e.HasIndex(x => new { x.VisitId, x.ProductId, x.Batch }, "uq_vp_line").IsUnique();
            e.HasOne(x => x.Visit).WithMany(x => x.Products).HasForeignKey(x => x.VisitId)
                .HasConstraintName("fk_vp_visit").OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId)
                .HasConstraintName("fk_vp_product").OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Review>(e =>
        {
            e.ToTable("reviews", t => t.HasCheckConstraint("ck_reviews_rating", "rating BETWEEN 1 AND 5"));
            e.HasKey(x => x.ReviewId);
            e.Property(x => x.ReviewId).UseIdentityAlwaysColumn();
            e.Property(x => x.Comment).HasMaxLength(1000);
            e.Property(x => x.Response).HasMaxLength(1000);
            e.Property(x => x.Status).HasMaxLength(15).HasDefaultValue("published");
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => x.VisitId, "uq_reviews_visit").IsUnique();
            e.HasOne(x => x.Visit).WithMany().HasForeignKey(x => x.VisitId)
                .HasConstraintName("fk_reviews_visit").OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Invoice>(e =>
        {
            e.ToTable("invoices", t => t.HasCheckConstraint("ck_invoices_amount", "amount >= 0"));
            e.HasKey(x => x.InvoiceId);
            e.Property(x => x.InvoiceId).UseIdentityAlwaysColumn();
            e.Property(x => x.InvoiceNumber).HasMaxLength(30);
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("unpaid");
            e.Property(x => x.IssuedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => x.InvoiceNumber, "uq_invoices_number").IsUnique();
            e.HasOne(x => x.Visit).WithMany().HasForeignKey(x => x.VisitId)
                .HasConstraintName("fk_invoices_visit").OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Payment>(e =>
        {
            e.ToTable("payments", t => t.HasCheckConstraint("ck_pay_amount", "amount > 0"));
            e.HasKey(x => x.PaymentId);
            e.Property(x => x.PaymentId).UseIdentityAlwaysColumn();
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Method).HasMaxLength(15);
            e.Property(x => x.IsRefund).HasDefaultValue(false);
            e.Property(x => x.PaidAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.Invoice).WithMany(x => x.Payments).HasForeignKey(x => x.InvoiceId)
                .HasConstraintName("fk_pay_invoice").OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens");
            e.HasKey(x => x.RefreshTokenId);
            e.Property(x => x.RefreshTokenId).UseIdentityAlwaysColumn();
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => x.TokenHash, "uq_refresh_tokens_hash").IsUnique();
            // удалили пользователя навсегда — его токены уходят вместе с ним
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
                .HasConstraintName("fk_refresh_tokens_user").OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<BookingRequest>(e =>
        {
            e.ToTable("booking_requests", t =>
            {
                t.HasCheckConstraint("ck_br_status", "status IN ('new', 'processing', 'done', 'rejected')");
                t.HasCheckConstraint("ck_br_phone", "phone ~ '^\\+7[0-9]{10}$'");
                // обработанная заявка помнит, кто и когда её закрыл
                t.HasCheckConstraint("ck_br_processed",
                    "status IN ('new', 'processing') OR (processed_by IS NOT NULL AND processed_at IS NOT NULL)");
            });
            e.HasKey(x => x.RequestId);
            e.Property(x => x.RequestId).UseIdentityAlwaysColumn();
            e.Property(x => x.ClientName).HasMaxLength(150);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(120);
            e.Property(x => x.Comment).HasMaxLength(500);
            e.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("new");
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => new { x.Status, x.CreatedAt }, "ix_br_status");
            e.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId)
                .HasConstraintName("fk_br_service").OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Barber).WithMany().HasForeignKey(x => x.BarberId)
                .HasConstraintName("fk_br_barber").OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Processor).WithMany().HasForeignKey(x => x.ProcessedBy)
                .HasConstraintName("fk_br_processor").OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<StockMove>(e =>
        {
            e.ToTable("stock_moves", t => t.HasCheckConstraint("ck_sm_quantity", "quantity > 0"));
            e.HasKey(x => x.StockMoveId);
            e.Property(x => x.StockMoveId).UseIdentityAlwaysColumn();
            e.Property(x => x.MoveType).HasMaxLength(10);
            e.Property(x => x.Quantity).HasPrecision(10, 2);
            e.Property(x => x.Batch).HasMaxLength(50);
            e.Property(x => x.StorageCell).HasMaxLength(20);
            e.Property(x => x.MovedAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId)
                .HasConstraintName("fk_sm_product").OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Visit).WithMany().HasForeignKey(x => x.VisitId)
                .HasConstraintName("fk_sm_visit").OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Performer).WithMany().HasForeignKey(x => x.PerformedBy)
                .HasConstraintName("fk_sm_performed_by").OnDelete(DeleteBehavior.Restrict);
        });
    }
}
