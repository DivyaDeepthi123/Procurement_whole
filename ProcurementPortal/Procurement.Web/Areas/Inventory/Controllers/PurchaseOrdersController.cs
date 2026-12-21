using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Procurement.Business.Interfaces;
using Procurement.Models.Constants;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Inventory.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Inventory.Controllers;

// InventoryAdmin: orders placed with suppliers. Goods are received against them (stock in).
[Area("Inventory")]
[Authorize(Roles = AppRoles.InventoryAdmin)]
public class PurchaseOrdersController : PortalController
{
    private readonly IPurchaseOrderService _orders;
    private readonly ISupplierService _suppliers;

    public PurchaseOrdersController(IPurchaseOrderService orders, ISupplierService suppliers)
    {
        _orders = orders;
        _suppliers = suppliers;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? status,
        int? supplierId,
        DateTime? from,
        DateTime? to,
        string? search,
        int page = 1
    )
    {
        var model = new PurchaseOrderListViewModel
        {
            Status = status,
            SupplierId = supplierId,
            From = from,
            To = to,
            Search = search,
        };
        if (from.HasValue && to.HasValue && from > to)
        {
            ModelState.AddModelError(nameof(model.To), "The end date must be on or after the start date.");
            model.Orders = new PagedList<PurchaseOrderDto.ListItem>(Enumerable.Empty<PurchaseOrderDto.ListItem>(), 1);
        }
        else
        {
            var result = await _orders.GetPurchaseOrdersPageAsync(
                ActorId,
                new PageQuery(page),
                status,
                supplierId,
                from,
                to,
                search
            );
            model.Orders = PagedList<PurchaseOrderDto.ListItem>.From(result);
        }

        model.Suppliers = (await _suppliers.GetSuppliersAsync(ActorId))
            .OrderBy(s => s.SupplierName)
            .Select(s => new SelectListItem(s.SupplierName, s.SupplierId.ToString()));
        model.Pager = PagerModel.For(
            model.Orders,
            nameof(Index),
            new
            {
                status,
                supplierId,
                from,
                to,
                search,
            }
        );
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        return View(await _orders.GetPurchaseOrderByIdAsync(ActorId, id));
    }

    // ---------------------------------------------------------------- Create

    // Without supplierId: choose the supplier. With it: quantities for the supplier's products.
    // fromSuggestions: start with the reorder suggestion quantities.
    [HttpGet]
    public async Task<IActionResult> Create(int? supplierId, bool fromSuggestions = false)
    {
        var model = new PurchaseOrderFormViewModel { SupplierId = supplierId };
        if (supplierId is null)
        {
            model.SupplierChoices = (await _suppliers.GetSuppliersAsync(ActorId, isActive: true))
                .OrderBy(s => s.SupplierName)
                .ToList();
            return View("Form", model);
        }

        await FillLinesAsync(model, existing: null);
        if (fromSuggestions)
        {
            var suggestion = (await _orders.GetReorderSuggestionsAsync(ActorId)).FirstOrDefault(s =>
                s.SupplierId == supplierId
            );
            foreach (var line in model.Lines)
                line.Quantity = suggestion?.Items.FirstOrDefault(i => i.ProductId == line.ProductId)?.SuggestedQuantity;
        }
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(PurchaseOrderFormViewModel model)
    {
        model.PurchaseOrderId = null;
        if (model.SupplierId is null)
            return RedirectToAction(nameof(Create));

        var items = ToItems(model);
        if (ModelState.IsValid && items.Count > 0)
        {
            var result = await _orders.CreatePurchaseOrderAsync(
                ActorId,
                new PurchaseOrderDto.Create { SupplierId = model.SupplierId.Value, Items = items }
            );
            if (result.Success)
            {
                Success(result.Message);
                return RedirectToAction(nameof(Details), new { id = result.Data });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        await FillLinesAsync(model, existing: null, keepQuantities: true);
        return View("Form", model);
    }

    // ---------------------------------------------------------------- Edit (Ordered only)

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var order = await _orders.GetPurchaseOrderByIdAsync(ActorId, id);
        if (order.Status != PurchaseOrderStatuses.Ordered)
        {
            Error($"Purchase order {order.OrderNumber} is {order.Status} and can no longer be changed.");
            return RedirectToAction(nameof(Details), new { id });
        }

        var model = new PurchaseOrderFormViewModel
        {
            PurchaseOrderId = id,
            OrderNumber = order.OrderNumber,
            SupplierId = order.SupplierId,
        };
        await FillLinesAsync(model, order);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, PurchaseOrderFormViewModel model)
    {
        var order = await _orders.GetPurchaseOrderByIdAsync(ActorId, id);
        model.PurchaseOrderId = id;
        model.OrderNumber = order.OrderNumber;
        model.SupplierId = order.SupplierId;

        var items = ToItems(model);
        if (ModelState.IsValid && items.Count > 0)
        {
            var result = await _orders.UpdatePurchaseOrderAsync(
                ActorId,
                id,
                new PurchaseOrderDto.Update { Items = items }
            );
            if (result.Success || result.Error == ServiceErrors.NotFound)
            {
                ShowResult(result);
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        await FillLinesAsync(model, order, keepQuantities: true);
        return View("Form", model);
    }

    // ---------------------------------------------------------------- Status changes

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        ShowResult(await _orders.CancelPurchaseOrderAsync(ActorId, id));
        return RedirectToAction(nameof(Details), new { id });
    }

    // Receives everything still due on every line (stock in) and marks the order Fulfilled.
    [HttpPost]
    public async Task<IActionResult> Receive(int id)
    {
        ShowResult(await _orders.ReceivePurchaseOrderAsync(ActorId, id));
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------------- Reorder suggestions

    [HttpGet]
    public async Task<IActionResult> Suggestions()
    {
        return View(await _orders.GetReorderSuggestionsAsync(ActorId));
    }

    // ---------------------------------------------------------------- Helpers

    private List<PurchaseOrderDto.ItemInput> ToItems(PurchaseOrderFormViewModel model)
    {
        var items = model
            .Lines.Where(l => (l.Quantity ?? 0) > 0)
            .Select(l => new PurchaseOrderDto.ItemInput
            {
                ProductId = l.ProductId,
                QuantityOrdered = l.Quantity!.Value,
            })
            .ToList();
        if (items.Count == 0)
            ModelState.AddModelError(string.Empty, "Enter a quantity for at least one product.");
        return items;
    }

    // The supplier's orderable products (active offer, active product) with this supplier's stock and reorder
    // level; when editing, also the order's own lines (locked price, quantity received so far).
    private async Task FillLinesAsync(
        PurchaseOrderFormViewModel model,
        PurchaseOrderDto.Details? existing,
        bool keepQuantities = false
    )
    {
        var supplier = await _suppliers.GetSupplierByIdAsync(ActorId, model.SupplierId!.Value);
        model.SupplierName = supplier.SupplierName;
        var stock = supplier.Products.GroupBy(o => o.ProductId).ToDictionary(g => g.Key, g => g.First());
        var posted = model.Lines.GroupBy(l => l.ProductId).ToDictionary(g => g.Key, g => g.First().Quantity);

        var lines = new List<OrderLineInput>();
        foreach (var item in existing?.Items ?? new())
        {
            stock.TryGetValue(item.ProductId, out var p);
            lines.Add(
                new OrderLineInput
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName,
                    SKU = item.SKU,
                    Price = item.UnitPrice,
                    LockedPrice = true,
                    QuantityReceived = item.QuantityReceived,
                    AvailableQuantity = p?.QuantityInStock ?? 0,
                    ReorderLevel = p?.ReorderLevel ?? 0,
                    Quantity = item.QuantityOrdered,
                }
            );
        }

        foreach (
            var offer in supplier.Products.Where(o =>
                o.IsActive && o.ProductIsActive && lines.All(l => l.ProductId != o.ProductId)
            )
        )
        {
            lines.Add(
                new OrderLineInput
                {
                    ProductId = offer.ProductId,
                    ProductName = offer.ProductName,
                    SKU = offer.SKU,
                    Price = offer.SupplierPrice,
                    IsPreferred = offer.IsPreferred,
                    AvailableQuantity = offer.QuantityInStock,
                    ReorderLevel = offer.ReorderLevel,
                }
            );
        }

        if (keepQuantities)
            foreach (var line in lines)
                line.Quantity = posted.GetValueOrDefault(line.ProductId);

        model.Lines = lines.OrderByDescending(l => l.LockedPrice).ThenBy(l => l.ProductName).ToList();
    }
}
