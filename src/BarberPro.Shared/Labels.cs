namespace BarberPro.Shared;

// Русские подписи для кодов, которые хранятся в базе (статусы, типы и т. д.)
public static class Labels
{
    public static readonly Dictionary<string, string> VisitStatuses = new()
    {
        ["new"] = "Новый",
        ["in_progress"] = "В работе",
        ["completed"] = "Завершён",
        ["paid"] = "Оплачен",
        ["cancelled"] = "Отменён",
    };

    public static readonly Dictionary<string, string> VisitServiceStatuses = new()
    {
        ["planned"] = "Запланирована",
        ["done"] = "Выполнена",
        ["cancelled"] = "Отменена",
    };

    public static readonly Dictionary<string, string> VisitProductStatuses = new()
    {
        ["planned"] = "Запланирован",
        ["issued"] = "Выдан",
    };

    public static readonly Dictionary<string, string> InvoiceStatuses = new()
    {
        ["unpaid"] = "Не оплачен",
        ["partially_paid"] = "Оплачен частично",
        ["paid"] = "Оплачен",
        ["cancelled"] = "Аннулирован",
    };

    public static readonly Dictionary<string, string> AppointmentStatuses = new()
    {
        ["booked"] = "Записан",
        ["confirmed"] = "Подтверждён",
        ["arrived"] = "Пришёл",
        ["completed"] = "Завершён",
        ["cancelled"] = "Отменён",
        ["no_show"] = "Неявка",
    };

    public static readonly Dictionary<string, string> AppointmentSources = new()
    {
        ["site"] = "Сайт",
        ["phone"] = "Телефон",
        ["walk_in"] = "Пришёл без записи",
    };

    public static readonly Dictionary<string, string> ReviewStatuses = new()
    {
        ["published"] = "Опубликован",
        ["hidden"] = "Скрыт",
    };

    public static readonly Dictionary<string, string> PaymentMethods = new()
    {
        ["cash"] = "Наличные",
        ["card"] = "Банковская карта",
        ["online"] = "Онлайн-оплата",
    };

    public static readonly Dictionary<string, string> MoveTypes = new()
    {
        ["receipt"] = "Поступление",
        ["reserve"] = "Резерв",
        ["issue"] = "Выдача в работу",
        ["return"] = "Возврат",
        ["write_off"] = "Списание",
    };

    public static readonly Dictionary<string, string> RequestStatuses = new()
    {
        ["new"] = "Новая",
        ["processing"] = "В работе",
        ["done"] = "Оформлена",
        ["rejected"] = "Отклонена",
    };

    public static readonly Dictionary<string, string> AuditActions = new()
    {
        ["INSERT"] = "Добавление",
        ["UPDATE"] = "Изменение",
        ["DELETE"] = "Удаление",
        ["LOGIN"] = "Вход",
        ["LOGOUT"] = "Выход",
        ["EXPORT"] = "Экспорт",
        ["IMPORT"] = "Импорт",
        ["BACKUP"] = "Резервная копия",
        ["RESTORE"] = "Восстановление",
        ["LOGIN_FAILED"] = "Неудачный вход",
        ["LOGIN_BLOCKED"] = "Вход заблокированного",
        ["UNAUTHORIZED"] = "Запрос без входа",
        ["ACCESS_DENIED"] = "Нет прав",
        ["NOT_FOUND"] = "Нет такой страницы",
        ["BLOCK"] = "Блокировка",
        ["UNBLOCK"] = "Разблокировка",
    };

    // таблицы, которые встречаются в журнале аудита
    public static readonly Dictionary<string, string> AuditTables = new()
    {
        ["users"] = "Пользователи",
        ["clients"] = "Клиенты",
        ["visits"] = "Визиты",
        ["invoices"] = "Счета",
        ["payments"] = "Платежи",
        ["stock_moves"] = "Движения склада",
        ["booking_requests"] = "Заявки с сайта",
        ["reviews"] = "Отзывы",
        ["http"] = "Запросы к Api",
    };

    // события безопасности: в журнале подсвечиваю их отдельно
    public static readonly HashSet<string> SecurityActions =
        ["LOGIN_FAILED", "LOGIN_BLOCKED", "UNAUTHORIZED", "ACCESS_DENIED", "NOT_FOUND", "BLOCK"];

    public static string Of(Dictionary<string, string> dict, string? code) =>
        code != null && dict.TryGetValue(code, out var label) ? label : code ?? "–";
}
