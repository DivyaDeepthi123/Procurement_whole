using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Inventory.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Inventory.Controllers;

// InventoryAdmin: stock history and low stock (read only). Stock is kept per supplier offer. It goes in when a
// purchase order is received (Fulfilled, PurchaseOrdersController) and out when a manager approves a request.
[Area("Inventory")]
[Authorize(Roles = AppRoles.InventoryAdmin)]
public class StockController : PortalController
{
    private readonly IStockService _stock;
    private readonly IProductService _products;

    public StockController(IStockService stock, IProductService products)
    {
        _stock = stock;
        _products = products;
    }

    // ---------------------------------------------------------------- History and low stock

    [HttpGet]
    public async Task<IActionResult> Transactions(
        DateTime? from,
        DateTime? to,
        int? productId,
        string? type,
        string? search,
        int page = 1
    )
    {
        var model = new TransactionListViewModel
        {
            From = from,
            To = to,
            ProductId = productId,
            Type = type,
            Search = search,
        };
        if (from.HasValue && to.HasValue && from > to)
        {
            ModelState.AddModelError(nameof(model.To), "The end date must be on or after the start date.");
            model.Transactions = new PagedList<StockDto.TransactionItem>(
                Enumerable.Empty<StockDto.TransactionItem>(),
                1,
                15
            );
        }
        else
        {
            var result = await _stock.GetTransactionsPageAsync(
                ActorId,
                new PageQuery(page, 15),
                from,
                to,
                productId,
                type,
                search
            );
            model.Transactions = PagedList<StockDto.TransactionItem>.From(result);
        }

        model.Products = (await _products.GetProductsAsync(ActorId))
            .OrderBy(p => p.ProductName)
            .Select(p => new SelectListItem($"{p.ProductName} ({p.SKU})", p.ProductId.ToString()));
        model.Pager = PagerModel.For(
            model.Transactions,
            nameof(Transactions),
            new
            {
                from,
                to,
                productId,
                type,
                search,
            }
        );
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Reorder(int page = 1)
    {
        var list = await _stock.GetReorderListAsync(ActorId);
        var paged = new PagedList<StockDto.ReorderItem>(
            list.OrderBy(i => i.AvailableQuantity - i.ReorderLevel)
                .ThenBy(i => i.ProductName)
                .ThenByDescending(i => i.IsPreferred),
            page,
            15
        );
        return View(new ReorderListViewModel { Items = paged, Pager = PagerModel.For(paged, nameof(Reorder)) });
    }
}
