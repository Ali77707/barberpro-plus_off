using BarberPro.Shared;

namespace BarberPro.Api.Common;

// Кто сейчас делает запрос: id и роль берутся из JWT (claims sub и role)
public class CurrentUser(IHttpContextAccessor accessor)
{
    public int? Id => int.TryParse(accessor.HttpContext?.User.FindFirst("sub")?.Value, out var id) ? id : null;

    public string? Role => accessor.HttpContext?.User.FindFirst("role")?.Value;

    public bool IsAdmin => Role == RoleCodes.Admin;

    // для мест, где без входа не попасть
    public int RequiredId => Id ?? throw new ApiException(401, "Нужно войти в систему");
}

// наборы ролей для [Authorize(Roles = ...)]
public static class Roles
{
    public const string Admin = RoleCodes.Admin;
    public const string Staff = "admin,receptionist,purchaser,barber";
    public const string AdminOrReceptionist = "admin,receptionist";
    public const string AdminOrPurchaser = "admin,purchaser";

    // рабочие операции делают сами сотрудники, админ БД их только смотрит
    public const string Receptionist = RoleCodes.Receptionist;
    public const string Barber = RoleCodes.Barber;
    public const string Purchaser = RoleCodes.Purchaser;
    public const string Client = RoleCodes.Client;
    public const string ReceptionistOrBarber = "receptionist,barber";
}
