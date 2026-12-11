using System.Globalization;
using System.Text.Encodings.Web;

using BarberPro.Shared;

using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BarberPro.Web.Infrastructure;

// Мелкие помощники для вьюх: ссылка сортировки в заголовке таблицы и вывод дат/денег
public static class HtmlHelpers
{
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    // клик по заголовку — сортировка по возрастанию, ещё клик — по убыванию
    public static IHtmlContent SortHeader(this IHtmlHelper html, string field, string title)
    {
        var request = html.ViewContext.HttpContext.Request;
        var current = request.Query["sort"].ToString();
        var asc = current == field || current == field + ",asc";
        var desc = current == field + ",desc";
        var url = ListUrl.With(request, ("sort", asc ? field + ",desc" : field), ("page", null));
        var arrow = asc ? " <i class=\"bi bi-caret-up-fill\"></i>" : desc ? " <i class=\"bi bi-caret-down-fill\"></i>" : "";
        return new HtmlString(
            $"<a class=\"sort-link\" href=\"{HtmlEncoder.Default.Encode(url)}\">{HtmlEncoder.Default.Encode(title)}{arrow}</a>");
    }

    // в базе время в UTC, показываю по Москве
    public static string Time(DateTime? utc) =>
        utc == null
            ? "–"
            : TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), Moscow)
                .ToString("dd.MM.yyyy HH:mm", Ru);

    public static string Day(DateTime? utc) => utc == null ? "–" : Time(utc)[..10];

    public static string Money(decimal value) => value.ToString("N2", Ru) + " ₽";

    public static string Month(DateOnly month) => month.ToString("MMM yy", Ru);

    public static string Num(decimal value) => value.ToString("0.##", Ru);

    // цена в прайсе на сайте: без копеек, «1 200 ₽»
    public static string Price(decimal value) => value.ToString("N0", Ru) + " ₽";

    // длительность услуги: 45 мин, 1 ч, 1 ч 15 мин
    public static string Duration(int minutes) => minutes switch
    {
        < 60 => $"{minutes} мин",
        _ when minutes % 60 == 0 => $"{minutes / 60} ч",
        _ => $"{minutes / 60} ч {minutes % 60} мин",
    };

    // цветная метка статуса: словарь подписей передаю, потому что «cancelled» есть и у записи, и у визита
    public static IHtmlContent Status(Dictionary<string, string> labels, string? code)
    {
        if (code == null)
        {
            return new HtmlString("–");
        }
        // спокойные метки: светлый фон и текст того же тона, в тёмной теме Bootstrap их сам приглушает
        var tone = code switch
        {
            "paid" or "completed" or "done" or "issued" or "published" => "success",
            "cancelled" or "rejected" or "no_show" or "hidden" => "secondary",
            "partially_paid" or "confirmed" or "arrived" or "processing" => "info",
            "unpaid" or "new" or "booked" or "planned" => "warning",
            "in_progress" => "primary",
            _ => "secondary",
        };
        var css = $"bg-{tone}-subtle text-{tone}-emphasis border border-{tone}-subtle";
        return new HtmlString($"<span class=\"badge {css}\">{HtmlEncoder.Default.Encode(Labels.Of(labels, code))}</span>");
    }

    // дата для поля datetime-local: по Москве, без секунд
    public static string LocalInput(DateTime moscow) => moscow.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);

    // дата-время из базы (UTC) в поле datetime-local по Москве
    public static string LocalInputUtc(DateTime utc) =>
        LocalInput(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Moscow));

    // UTC из базы — в московское время без указания зоны (для формы записи)
    public static DateTime MoscowFromUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Moscow);

    public static DateTime MoscowNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Moscow);
}
