using BarberPro.Api.Common;
using BarberPro.Api.Services;
using BarberPro.Shared;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberPro.Api.Controllers;

// номенклатура запчастей
// смотрят все сотрудники, номенклатуру ведут закупщик и админ
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/products")]
public class PartsController(CatalogService catalog) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ProductDto>> List([FromQuery] CatalogListQuery q) => catalog.ListPartsAsync(q);

    [HttpGet("{id:int}")]
    public Task<ProductDto> Get(int id) => catalog.GetPartAsync(id);

    [Authorize(Roles = Roles.AdminOrPurchaser)]
    [HttpPost]
    public async Task<IActionResult> Create(ProductSaveRequest r)
    {
        var created = await catalog.CreatePartAsync(r);
        return CreatedAtAction(nameof(Get), new { id = created.ProductId }, created);
    }

    [Authorize(Roles = Roles.AdminOrPurchaser)]
    [HttpPut("{id:int}")]
    public Task<ProductDto> Update(int id, ProductSaveRequest r) => catalog.UpdatePartAsync(id, r);

    [Authorize(Roles = Roles.AdminOrPurchaser)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, bool hard = false)
    {
        // в корзину может тот, кому разрешено редактировать, а навсегда — только админ
        if (hard && !User.IsInRole(Roles.Admin))
        {
            return Forbid();
        }
        await (hard ? catalog.DeletePartForeverAsync(id) : catalog.TrashPartAsync(id));
        return NoContent();
    }

    [Authorize(Roles = Roles.AdminOrPurchaser)]
    [HttpPost("{id:int}/restore")]
    public async Task<IActionResult> Restore(int id)
    {
        await catalog.RestorePartAsync(id);
        return NoContent();
    }
}
