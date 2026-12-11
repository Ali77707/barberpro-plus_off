namespace BarberPro.Shared;

// всё, что нужно графикам админки, в одном ответе сервиса статистики
public record DashboardDto(
    StatsSummaryDto Summary,
    IReadOnlyList<StatusCountDto> VisitsByStatus,
    IReadOnlyList<RevenueMonthDto> RevenueByMonth,
    IReadOnlyList<BarberWorkloadDto> BarberWorkload,
    IReadOnlyList<ProductBelowMinDto> ProductsBelowMin,
    UserStatsDto Users,
    IReadOnlyList<RoleCountDto> UsersByRole,
    IReadOnlyList<MonthCountDto> RegistrationsByMonth,
    IReadOnlyList<SecurityDayDto> SecurityByDay,
    IReadOnlyList<SuspiciousIpDto> SuspiciousIps,
    IReadOnlyList<NewByMonthDto> NewByMonth,
    IReadOnlyList<VisitDurationMonthDto> VisitDurationByMonth,
    IReadOnlyList<TopServiceDto> TopServices,
    IReadOnlyList<TopProductDto> TopProducts);

public record StatsSummaryDto(int Clients, int Users, int ActiveVisits, decimal TotalDebt);

public record StatusCountDto(string Status, int Visits);

public record RevenueMonthDto(DateOnly Month, decimal Income, decimal Refunds);

public record BarberWorkloadDto(int BarberId, string Barber, int ActiveVisits, int CompletedVisits, decimal Revenue);

public record ProductBelowMinDto(int ProductId, string Article, string Name, int MinStock, decimal OnHand)
{
    public decimal ToOrder => MinStock - OnHand;
}

// активные — входили за последние 30 дней и не заблокированы
public record UserStatsDto(int Total, int Active, int Blocked, int Deleted);

public record RoleCountDto(string Role, int Users);

public record MonthCountDto(DateOnly Month, int Count);

public record SecurityDayDto(DateOnly Day, int Logins, int Failed, int Denied, int NotFound);

public record SuspiciousIpDto(string Ip, int Attempts, DateTime LastAt);

public record NewByMonthDto(DateOnly Month, int Clients, int Visits);

public record VisitDurationMonthDto(DateOnly Month, int Closed, decimal? AvgMinutes);

public record TopServiceDto(string Name, int Times, decimal Revenue);

public record TopProductDto(string Article, string Name, string Unit, decimal Used);
