using System.Linq.Expressions;

using BarberPro.Api.Common;
using BarberPro.Api.Data;
using BarberPro.Api.Entities;
using BarberPro.Shared;

using Microsoft.EntityFrameworkCore;

namespace BarberPro.Api.Services;

// Справочники: услуги барбершопа и товары/расходные материалы
public class CatalogService(AppDbContext db)
{
    private static readonly Expression<Func<Service, ServiceDto>> ServiceToDto = s => new ServiceDto(
        s.ServiceId, s.Name, s.Category, s.DurationMinutes, s.Price, s.Description, s.DeletedAt);

    private static readonly Expression<Func<Product, ProductDto>> ProductToDto = p => new ProductDto(
        p.ProductId, p.Article, p.Name, p.Category, p.Unit, p.Price, p.MinStock, p.DeletedAt);

    private static readonly Dictionary<string, Expression<Func<Service, object?>>> ServiceSort = new()
    {
        ["id"] = s => s.ServiceId,
        ["name"] = s => s.Name,
        ["category"] = s => s.Category,
        ["price"] = s => s.Price,
        ["duration"] = s => s.DurationMinutes,
    };

    private static readonly Dictionary<string, Expression<Func<Product, object?>>> ProductSort = new()
    {
        ["id"] = p => p.ProductId,
        ["article"] = p => p.Article,
        ["name"] = p => p.Name,
        ["category"] = p => p.Category,
        ["price"] = p => p.Price,
        ["minstock"] = p => p.MinStock,
    };

    // ---------- услуги ----------

    public Task<PagedResult<ServiceDto>> ListServicesAsync(CatalogListQuery q)
    {
        var query = db.Services.WithTrash(q.Deleted);
        if (q.Search.Like() is { } like)
        {
            query = query.Where(s => EF.Functions.ILike(s.Name, like));
        }
        if (!string.IsNullOrEmpty(q.Category))
        {
            query = query.Where(s => s.Category == q.Category);
        }
        return query.SortBy(q.Sort, ServiceSort, "category").ToPagedAsync(q, ServiceToDto);
    }

    public async Task<ServiceDto> GetServiceAsync(int id) =>
        await db.Services.IgnoreQueryFilters().Where(s => s.ServiceId == id).Select(ServiceToDto).SingleOrDefaultAsync()
        ?? throw ApiException.NotFound("Услуга");

    public async Task<ServiceDto> CreateServiceAsync(ServiceSaveRequest r)
    {
        var s = new Service();
        Fill(s, r);
        db.Services.Add(s);
        await db.SaveChangesAsync();
        return await GetServiceAsync(s.ServiceId);
    }

    // Цена и длительность меняются только у самой услуги: в уже оформленных визитах
    // они зафиксированы, поэтому старые счета не «поедут»
    public async Task<ServiceDto> UpdateServiceAsync(int id, ServiceSaveRequest r)
    {
        var s = await db.Services.SingleOrDefaultAsync(x => x.ServiceId == id) ?? throw ApiException.NotFound("Услуга");
        Fill(s, r);
        await db.SaveChangesAsync();
        return await GetServiceAsync(id);
    }

    public Task TrashServiceAsync(int id) => db.MoveToTrashAsync<Service>(s => s.ServiceId == id, "Услуга");
    public Task RestoreServiceAsync(int id) => db.RestoreAsync<Service>(s => s.ServiceId == id, "Услуга");
    public Task DeleteServiceForeverAsync(int id) => db.DeleteForeverAsync<Service>(s => s.ServiceId == id, "Услуга");

    // ---------- товары ----------

    public Task<PagedResult<ProductDto>> ListPartsAsync(CatalogListQuery q)
    {
        var query = db.Products.WithTrash(q.Deleted);
        if (q.Search.Like() is { } like)
        {
            query = query.Where(p => EF.Functions.ILike(p.Name, like) || EF.Functions.ILike(p.Article, like));
        }
        if (!string.IsNullOrEmpty(q.Category))
        {
            query = query.Where(p => p.Category == q.Category);
        }
        return query.SortBy(q.Sort, ProductSort, "name").ToPagedAsync(q, ProductToDto);
    }

    public async Task<ProductDto> GetPartAsync(int id) =>
        await db.Products.IgnoreQueryFilters().Where(p => p.ProductId == id).Select(ProductToDto).SingleOrDefaultAsync()
        ?? throw ApiException.NotFound("Товар");

    public async Task<ProductDto> CreatePartAsync(ProductSaveRequest r)
    {
        var p = new Product();
        Fill(p, r);
        db.Products.Add(p);
        await db.SaveChangesAsync();
        return await GetPartAsync(p.ProductId);
    }

    public async Task<ProductDto> UpdatePartAsync(int id, ProductSaveRequest r)
    {
        var p = await db.Products.SingleOrDefaultAsync(x => x.ProductId == id) ?? throw ApiException.NotFound("Товар");
        // по артикулу товар ищут на складе, поэтому, если по нему уже были движения, артикул не меняю
        if (p.Article != r.Article && await db.StockMoves.AnyAsync(m => m.ProductId == id))
        {
            throw ApiException.Field(nameof(r.Article), "По товару уже есть движения на складе, артикул менять нельзя");
        }
        Fill(p, r);
        await db.SaveChangesAsync();
        return await GetPartAsync(id);
    }

    public Task TrashPartAsync(int id) => db.MoveToTrashAsync<Product>(p => p.ProductId == id, "Товар");
    public Task RestorePartAsync(int id) => db.RestoreAsync<Product>(p => p.ProductId == id, "Товар");
    public Task DeletePartForeverAsync(int id) => db.DeleteForeverAsync<Product>(p => p.ProductId == id, "Товар");

    private static void Fill(Service s, ServiceSaveRequest r)
    {
        s.Name = r.Name.Trim();
        s.Category = r.Category.Trim();
        s.DurationMinutes = r.DurationMinutes;
        s.Price = r.Price;
        s.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
    }

    private static void Fill(Product p, ProductSaveRequest r)
    {
        p.Article = r.Article.Trim();
        p.Name = r.Name.Trim();
        p.Category = r.Category.Trim();
        p.Unit = r.Unit;
        p.Price = r.Price;
        p.MinStock = r.MinStock;
    }
}
