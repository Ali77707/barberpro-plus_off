using System.Linq.Expressions;
using System.Text.Json;

using BarberPro.Api.Common;
using BarberPro.Api.Services;
using BarberPro.Shared;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using Npgsql;

namespace BarberPro.Api.Tests;

// Модульные тесты: бизнес-правила без базы и без Docker, поэтому идут за доли секунды.
// Всё, что зависит от триггеров и процедур, проверяю в интеграционных тестах
public class RulesTests
{
    // ---------- переходы статусов визита ----------

    [Fact]
    public void Receptionist_FromNew_CanStartOrCancel()
    {
        Assert.Equal(["in_progress", "cancelled"], VisitRules.MovesFor(RoleCodes.Receptionist, "new"));
        // в работе администратор приёмной либо завершает визит, либо отменяет его
        Assert.Equal(["completed", "cancelled"], VisitRules.MovesFor(RoleCodes.Receptionist, "in_progress"));
    }

    [Fact]
    public void Barber_OnlyTakesInWorkAndCompletes()
    {
        Assert.Equal(["in_progress"], VisitRules.MovesFor(RoleCodes.Barber, "new"));
        Assert.Equal(["completed"], VisitRules.MovesFor(RoleCodes.Barber, "in_progress"));
        // отменить визит мастер не может ни на каком этапе
        Assert.DoesNotContain(VisitRules.BarberMoves.Values, moves => moves.Contains("cancelled"));
    }

    [Theory]
    [InlineData(RoleCodes.Client)]
    [InlineData(RoleCodes.Admin)]
    [InlineData(RoleCodes.Purchaser)]
    public void OtherRoles_CannotMoveStatus(string role)
    {
        foreach (var status in Labels.VisitStatuses.Keys)
        {
            Assert.Empty(VisitRules.MovesFor(role, status));
        }
    }

    [Theory]
    [InlineData("paid")]
    [InlineData("cancelled")]
    public void FinishedVisit_HasNoMoves(string status)
    {
        Assert.Empty(VisitRules.MovesFor(RoleCodes.Receptionist, status));
        Assert.Empty(VisitRules.MovesFor(RoleCodes.Barber, status));
    }

    [Theory]
    [InlineData("new", true)]
    [InlineData("in_progress", true)]
    [InlineData("completed", false)]
    [InlineData("paid", false)]
    [InlineData("cancelled", false)]
    public void Lines_AreEditableOnlyBeforeCompletion(string status, bool editable)
    {
        Assert.Equal(editable, VisitRules.EditableLines.Contains(status));
    }

    [Fact]
    public void Rules_UseOnlyRealStatuses()
    {
        // защита от опечатки: в правилах только статусы, которые есть в БД (Labels повторяет CHECK)
        var all = VisitRules.ReceptionistMoves.Concat(VisitRules.BarberMoves)
            .SelectMany(x => x.Value.Append(x.Key))
            .Concat(VisitRules.EditableLines);
        Assert.All(all, s => Assert.Contains(s, Labels.VisitStatuses.Keys));
    }

    // ---------- запись на приём ----------

    private static readonly DateTime Now = new(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc); // 12:00 по Москве

    [Fact]
    public void Slot_MoscowTimeIsSavedAsUtc()
    {
        var start = WorkflowService.CheckSlot(new DateTime(2026, 11, 21, 15, 0, 0), Now);

        Assert.Equal(new DateTime(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc), start);
    }

    [Fact]
    public void Slot_InThePast_IsFieldError()
    {
        // 11:00 по Москве, а сейчас уже 12:00
        var ex = Assert.Throws<ApiException>(() =>
            WorkflowService.CheckSlot(new DateTime(2026, 11, 20, 11, 0, 0), Now));

        Assert.Equal(422, ex.StatusCode);
        Assert.Equal("Это время уже прошло", ex.Errors!["slotStart"]);
    }

    [Fact]
    public void Slot_FurtherThan90Days_IsFieldError()
    {
        var ex = Assert.Throws<ApiException>(() =>
            WorkflowService.CheckSlot(new DateTime(2027, 3, 1, 12, 0, 0), Now));

        Assert.True(ex.Errors!.ContainsKey("slotStart"));
    }

    [Fact]
    public void Slot_WithinFiveMinutes_IsAllowed()
    {
        // клиент заполняет форму пару минут, поэтому небольшое опоздание прощаю
        var start = WorkflowService.CheckSlot(new DateTime(2026, 11, 20, 12, 3, 0), Now);

        Assert.Equal(new DateTime(2026, 11, 20, 9, 3, 0, DateTimeKind.Utc), start);
    }

    // ---------- желаемое время в заявке с сайта ----------

    [Fact]
    public void Request_InThePast_IsFieldError()
    {
        var ex = Assert.Throws<ApiException>(() =>
            RequestsService.CheckDesiredAt(new DateTime(2026, 11, 20, 10, 0, 0), Now));

        Assert.Equal(422, ex.StatusCode);
        Assert.True(ex.Errors!.ContainsKey("desiredAt"));
    }

    [Fact]
    public void Request_FurtherThan90Days_IsFieldError()
    {
        var ex = Assert.Throws<ApiException>(() =>
            RequestsService.CheckDesiredAt(new DateTime(2027, 4, 1, 12, 0, 0), Now));

        Assert.True(ex.Errors!.ContainsKey("desiredAt"));
    }

    // ---------- скрытие ФИО для админа ----------

    [Fact]
    public void MaskName_HidesPersonButNotCompany()
    {
        Assert.Equal("Д*****в В. С.", PersonalData.MaskName("Дорохов Виктор Станиславович"));
        Assert.Equal("ООО «ТехноСтрой»", PersonalData.MaskName("ООО «ТехноСтрой»"));
        Assert.Equal("{\"full_name\": \"Р******а И. П.\"}", PersonalData.MaskJson("{\"full_name\": \"Романова Ирина Павловна\"}"));
    }

    // ---------- сортировка и поиск в списках ----------

    private record Row(int Id, string Name);

    private static readonly Dictionary<string, Expression<Func<Row, object?>>> SortFields = new()
    {
        ["id"] = r => r.Id,
        ["name"] = r => r.Name,
    };

    private static readonly IQueryable<Row> Rows = new[] { new Row(2, "Б"), new Row(1, "В"), new Row(3, "А") }.AsQueryable();

    [Fact]
    public void SortBy_AscDescAndDefault()
    {
        Assert.Equal([1, 2, 3], Rows.SortBy("id,asc", SortFields, "name").Select(r => r.Id));
        Assert.Equal([3, 2, 1], Rows.SortBy("ID,desc", SortFields, "name").Select(r => r.Id));
        // в адресе сортировки нет — беру по умолчанию
        Assert.Equal(["А", "Б", "В"], Rows.SortBy(null, SortFields, "name").Select(r => r.Name));
    }

    [Fact]
    public void SortBy_UnknownField_Is400WithAllowedList()
    {
        var ex = Assert.Throws<ApiException>(() => Rows.SortBy("password", SortFields, "name"));

        Assert.Equal(400, ex.StatusCode);
        Assert.Contains("id, name", ex.Message);
    }

    [Fact]
    public void Like_TrimsAndSkipsEmpty()
    {
        Assert.Equal("%иванов%", "  иванов ".Like());
        Assert.Null("   ".Like());
        Assert.Null(((string?)null).Like());
    }

    // ---------- единый формат ошибок ----------

    // прогоняю middleware на «пустом» запросе, внутри которого вылетает ошибка
    private static async Task<(int Code, ErrorResponse Body)> RunMiddlewareAsync(Exception error)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ErrorMiddleware(_ => throw error, NullLogger<ErrorMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var body = await JsonSerializer.DeserializeAsync<ErrorResponse>(context.Response.Body, JsonSerializerOptions.Web);
        return (context.Response.StatusCode, body!);
    }

    private static PostgresException Pg(string sqlState, string message = "ошибка", string? constraint = null) =>
        new(message, "ERROR", "ERROR", sqlState, constraintName: constraint);

    [Fact]
    public async Task Middleware_UniqueViolationInsideEf_Is409WithClearText()
    {
        // EF заворачивает ошибку PostgreSQL в DbUpdateException — middleware должен найти её внутри
        var error = new DbUpdateException("save failed", Pg(PostgresErrorCodes.UniqueViolation, constraint: "uq_clients_phone"));

        var (code, body) = await RunMiddlewareAsync(error);

        Assert.Equal(409, code);
        Assert.Equal("Клиент с таким телефоном уже есть (возможно, в корзине)", body.Message);
    }

    [Fact]
    public async Task Middleware_RaiseFromProcedure_Is409WithTextFromDb()
    {
        var (code, body) = await RunMiddlewareAsync(Pg(PostgresErrorCodes.RaiseException, "Сумма оплаты больше долга"));

        Assert.Equal(409, code);
        Assert.Equal("Сумма оплаты больше долга", body.Message);
    }

    [Fact]
    public async Task Middleware_CheckViolation_Is422()
    {
        var (code, _) = await RunMiddlewareAsync(Pg(PostgresErrorCodes.CheckViolation, constraint: "ck_products_price"));

        Assert.Equal(422, code);
    }

    [Fact]
    public async Task Middleware_UnknownError_Is500WithoutDetails()
    {
        var (code, body) = await RunMiddlewareAsync(new InvalidOperationException("строка подключения: Password=secret"));

        Assert.Equal(500, code);
        // наружу не должно утечь ничего из текста исключения
        Assert.DoesNotContain("secret", body.Message);
    }

    [Fact]
    public void ValidationErrors_Are422WithCamelCaseFields_BrokenJsonIs400()
    {
        var state = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
        state.AddModelError("DisplayName", "Укажите имя");
        var result = ValidationResponse.Create(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor(), state));

        var unprocessable = Assert.IsType<UnprocessableEntityObjectResult>(result);
        Assert.Equal("Укажите имя", ((ErrorResponse)unprocessable.Value!).Errors!["displayName"]);

        var broken = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
        broken.AddModelError("$.phone", "JSON не разобрать");
        Assert.IsType<BadRequestObjectResult>(
            ValidationResponse.Create(new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor(), broken)));
    }

    // ---------- номер визита и этапы для клиента ----------

    [Theory]
    [InlineData("ВЗ-2026-00012", "ВЗ-2026-00012")]
    [InlineData("вз 2026 12", "ВЗ-2026-00012")]
    [InlineData("2026-3", "ВЗ-2026-00003")]
    [InlineData("12", null)]
    [InlineData("", null)]
    public void VisitNumber_IsNormalized(string input, string? expected) =>
        Assert.Equal(expected, VisitStages.Normalize(input));

    [Fact]
    public void VisitStages_NewIsFirst_PaidIsLast_CancelledIsOutside()
    {
        Assert.Equal(0, VisitStages.IndexOf("new"));
        Assert.Equal(1, VisitStages.IndexOf("in_progress"));
        Assert.Equal(VisitStages.Public.Length - 1, VisitStages.IndexOf("paid"));
        Assert.Equal(-1, VisitStages.IndexOf("cancelled"));
    }
}
