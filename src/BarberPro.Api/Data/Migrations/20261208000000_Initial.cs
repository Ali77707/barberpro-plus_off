using BarberPro.Api.Data;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarberPro.Api.Data.Migrations
{
    // Первая миграция. EF мог бы сгенерировать CREATE TABLE сам, но я заменил их
    // своими SQL-скриптами из курсовой: в них все CHECK-ограничения, функции,
    // представления, процедуры и триггеры, которые EF описать не умеет.
    // Атрибуты нужны, чтобы EF нашёл миграцию без отдельного Designer-файла.
    [DbContext(typeof(AppDbContext))]
    [Migration("20261208000000_Initial")]
    public partial class Initial : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.Read("01_tables.sql"));
            migrationBuilder.Sql(SqlScripts.Read("02_logic.sql"));
            migrationBuilder.Sql(SqlScripts.Read("03_rls.sql"));
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // CASCADE сносит вместе с таблицами представления и триггеры
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS audit_log, refresh_tokens, booking_requests, stock_moves,
                    reviews, payments, invoices, visit_products, visit_services, visits,
                    appointments, products, services, clients, users, roles CASCADE;
                DROP PROCEDURE IF EXISTS sp_client_add, sp_client_update, sp_client_delete,
                    sp_open_visit, sp_assign_barber, sp_issue_product, sp_register_payment,
                    sp_close_visit;
                DROP FUNCTION IF EXISTS fn_app_user_id, fn_user_role, fn_visit_total,
                    fn_stock_on_hand, fn_stock_available, fn_invoice_paid,
                    trg_visits_guard, trg_appointments_guard, trg_stock_moves_guard,
                    trg_immutable, trg_payments_guard, trg_reviews_guard, trg_audit;
                """);
        }
    }
}
