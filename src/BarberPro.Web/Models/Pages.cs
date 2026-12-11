using BarberPro.Shared;

namespace BarberPro.Web.Models;

// Модели страниц: данные из Api + форма, которую на странице заполняют

public class CabinetHomePage
{
    public required ClientDto Profile { get; init; }
    public List<AppointmentDto> Upcoming { get; init; } = [];
    public List<VisitDto> Active { get; init; } = [];
    public List<VisitDto> AwaitingReview { get; init; } = [];
    public List<VisitDto> WithDebt { get; init; } = [];
}

// запись на приём: клиент записывает себя, администратор приёмной — выбранного клиента
public class BookPage
{
    public ClientDto? Client { get; init; }
    public List<ServiceDto> Services { get; init; } = [];
    public List<BarberDto> Barbers { get; init; } = [];
    public AppointmentSaveRequest Form { get; init; } = new();

    // если запись оформляется по заявке с сайта — номер заявки и её данные
    public int? FromRequestId { get; init; }
    public BookingRequestDto? FromRequest { get; init; }
}

public class OpenPage
{
    public required AppointmentDto Appointment { get; init; }
    public OpenVisitRequest Form { get; init; } = new();
}

// Карточка визита. Mode — кто смотрит: client, receptionist, barber
// (от этого зависят кнопки), справочники нужны только сотрудникам
public class VisitPage
{
    public required VisitDetailsDto Visit { get; init; }
    public required string Mode { get; init; }

    // барбер работает только со своими визитами
    public bool CanAct { get; init; } = true;
    public List<ServiceDto> Services { get; init; } = [];
    public List<ProductDto> Products { get; init; } = [];
    public List<BarberDto> Barbers { get; init; } = [];
    public ReviewSaveRequest Review { get; init; } = new();

    public string Status => Visit.Header.Status;

    // услуги и товары можно менять, пока визит не завершён
    public bool LinesEditable => CanAct && Mode != RoleCodes.Client && VisitRules.EditableLines.Contains(Status);

    // клиент может оставить один отзыв по завершённому визиту
    public bool Reviewable => Mode == RoleCodes.Client && Status is "completed" or "paid" && Visit.Reviews.Count == 0;
}

public class ReceiptPage
{
    public List<ProductDto> Products { get; init; } = [];
    public StockReceiptRequest Form { get; init; } = new();
}

public class ToIssuePage
{
    public List<ProductToIssueDto> Items { get; init; } = [];

    // партии с остатком по каждому товару, чтобы выбрать, откуда выдавать
    public Dictionary<int, List<StockBalanceDto>> Batches { get; init; } = [];
}

public record BelowMinItem(ProductDto Product, decimal Available);

// главная: прайс, список барберов, проверка статуса визита и заявка без регистрации
public class HomePage
{
    public List<ServiceDto> Services { get; init; } = [];
    public List<BarberDto> Barbers { get; init; } = [];
    public VisitStatusQuery StatusQuery { get; init; } = new();
    public VisitStatusDto? Status { get; set; }
    public BookingRequestSaveRequest Request { get; init; } = new();

    // какую из двух форм отправили: общую ошибку от Api показываю только под ней
    public string? Posted { get; init; }

    public IEnumerable<ServiceDto> InGroup(string group) => Services.Where(s => s.Category == group);
}
