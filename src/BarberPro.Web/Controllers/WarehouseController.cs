using BarberPro.Shared;
using BarberPro.Web.Infrastructure;
using BarberPro.Web.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Web.Controllers;

// Рабочее место закупщика: что выдать мастерам, приход партий, остатки и движения
[Authorize(Roles = RoleCodes.Purchaser)]
public class WarehouseController(ApiClient api) : SiteController
{
    // товары из визитов, которые ещё не выдали барберам
    public async Task<IActionResult> Index()
    {
        var items = await api.GetAsync<List<ProductToIssueDto>>("/api/stock/to-issue");
        var batches = new Dictionary<int, List<StockBalanceDto>>();
        foreach (var productId in items.Select(i => i.ProductId).Distinct())
        {
            batches[productId] = await api.GetAsync<List<StockBalanceDto>>($"/api/stock/batches?productId={productId}");
        }
        return View(new ToIssuePage { Items = items, Batches = batches });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Issue(StockIssueRequest form)
    {
        await RunAndNotifyAsync(() => api.PostAsync("/api/stock/issue", form),
            $"Выдано {HtmlHelpers.Num(form.Quantity)} из партии {form.Batch}");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Receipt(int? productId) =>
        View(new ReceiptPage { Products = await ProductsAsync(), Form = new StockReceiptRequest { ProductId = productId ?? 0 } });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Receipt([Bind(Prefix = "Form")] StockReceiptRequest form)
    {
        if (ModelState.IsValid && await TryApiAsync(() => api.PostAsync("/api/stock/receipt", form), "Form"))
        {
            TempData["Success"] = $"Партия {form.Batch} оприходована в ячейку {form.StorageCell}";
            return RedirectToAction(nameof(Stock), new { search = form.Batch });
        }
        return View(new ReceiptPage { Products = await ProductsAsync(), Form = form });
    }

    // остатки по партиям + сверху товары, которых меньше минимального запаса
    public async Task<IActionResult> Stock([FromQuery] ListQuery q)
    {
        ViewBag.Query = q;
        var products = await ProductsAsync();
        var stock = await api.AllAsync<StockBalanceDto>("/api/stock");
        var available = stock.GroupBy(s => s.ProductId).ToDictionary(g => g.Key, g => g.Sum(s => s.Available));
        ViewBag.BelowMin = products
            .Select(p => new BelowMinItem(p, available.GetValueOrDefault(p.ProductId)))
            .Where(x => x.Available < x.Product.MinStock)
            .OrderBy(x => x.Available - x.Product.MinStock)
            .ToList();
        return View(await api.GetAsync<PagedResult<StockBalanceDto>>("/api/stock" + ListUrl.ToApiQuery(q)));
    }

    public async Task<IActionResult> Moves([FromQuery] StockMoveListQuery q)
    {
        q.Sort ??= "moved,desc";
        ViewBag.Query = q;
        return View(await api.GetAsync<PagedResult<StockMoveDto>>("/api/stock-moves" + ListUrl.ToApiQuery(q)));
    }

    private Task<List<ProductDto>> ProductsAsync() => api.AllAsync<ProductDto>("/api/products?sort=name");
}
