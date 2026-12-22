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
    private readonly IProductService _products;

    public PurchaseOrdersController(IPurchaseOrderService orders, ISupplierService suppliers, IProductService products)
    {
        _orders = orders;
        _suppliers = suppliers;
        _products = products;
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

    // Without supplierId (New order): every active product, each with "Add to cart"; orders are placed from the cart.
    //   search: product name or SKU. stock = "low": only products whose total stock is below their reorder level.
    // With supplierId (New purchase order on a supplier's page): quantities for that supplier's products.
    [HttpGet]
    public async Task<IActionResult> Create(int? supplierId, string? search, string? stock)
    {
        if (supplierId is null)
        {
            var onlyLow = stock == "low";
            IEnumerable<PurchaseOrderDto.ReorderProduct> products = await _orders.GetReorderProductsAsync(
                ActorId,
                onlyLow
            );
            var term = search?.Trim();
            if (!string.IsNullOrEmpty(term))
                products = products.Where(p =>
                    p.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || p.SKU.Contains(term, StringComparison.OrdinalIgnoreCase)
                );
            return View(
                "Products",
                new OrderProductsViewModel
                {
                    Products = products.ToList(),
                    Search = term,
                    Stock = onlyLow ? "low" : null,
                }
            );
        }

        var model = new PurchaseOrderFormViewModel { SupplierId = supplierId };
        await FillLinesAsync(model, existing: null);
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

    // Old Low stock address: now New order with the "Below reorder level" filter.
    [HttpGet]
    public IActionResult Suggestions() => RedirectToAction(nameof(Create), new { stock = "low" });

    // ---------------------------------------------------------------- Cart (session only)

    // "Add to cart" pop-up on the New order page: one product from the chosen supplier.
    // Goes back to New order with the same search and stock filter.
    [HttpPost]
    public async Task<IActionResult> AddToCart(
        int productId,
        int? productSupplierId,
        int? quantity,
        string? search = null,
        string? stock = null
    )
    {
        IActionResult Back() =>
            RedirectToAction(
                nameof(Create),
                new
                {
                    search = string.IsNullOrWhiteSpace(search) ? null : search,
                    stock = string.IsNullOrEmpty(stock) ? null : stock,
                }
            );

        if (productSupplierId is null || quantity is null or < 1)
        {
            Error("Choose a supplier and a quantity of at least 1.");
            return Back();
        }

        var product = await _products.GetProductByIdAsync(ActorId, productId);
        var offer = product.Suppliers.FirstOrDefault(o => o.ProductSupplierId == productSupplierId);
        if (offer is null || !offer.IsActive || !offer.SupplierIsActive || !product.IsActive)
        {
            Error("This supplier can no longer supply this product. Choose another supplier.");
            return Back();
        }

        PurchaseCart.Add(
            HttpContext.Session,
            new CartLine
            {
                ProductSupplierId = offer.ProductSupplierId,
                ProductId = product.ProductId,
                ProductName = product.ProductName,
                SKU = product.SKU,
                SupplierId = offer.SupplierId,
                SupplierName = offer.SupplierName,
                UnitPrice = offer.SupplierPrice,
                Quantity = quantity.Value,
            }
        );
        return Back();
    }

    [HttpGet]
    public IActionResult Cart()
    {
        return View(new CartViewModel { Lines = PurchaseCart.Get(HttpContext.Session) });
    }

    // One cart line's quantity. The cart page posts it on its own when a quantity is changed.
    [HttpPost]
    public IActionResult UpdateCartLine(int productSupplierId, int? quantity)
    {
        if (quantity is null or < 1)
        {
            Error("Quantities must be at least 1. Use Remove to take an item out of the cart.");
            return RedirectToAction(nameof(Cart));
        }
        var cart = PurchaseCart.Get(HttpContext.Session);
        var line = cart.FirstOrDefault(l => l.ProductSupplierId == productSupplierId);
        if (line is not null)
        {
            line.Quantity = quantity.Value;
            PurchaseCart.Save(HttpContext.Session, cart);
        }
        return RedirectToAction(nameof(Cart));
    }

    [HttpPost]
    public IActionResult RemoveFromCart(int productSupplierId)
    {
        var cart = PurchaseCart.Get(HttpContext.Session);
        cart.RemoveAll(l => l.ProductSupplierId == productSupplierId);
        PurchaseCart.Save(HttpContext.Session, cart);
        return RedirectToAction(nameof(Cart));
    }

    [HttpPost]
    public IActionResult EmptyCart()
    {
        PurchaseCart.Save(HttpContext.Session, new());
        return RedirectToAction(nameof(Cart));
    }

    // One purchase order per supplier in the cart. Orders that are placed leave the cart; a supplier whose
    // order is refused stays in the cart with the reason shown, so it can be fixed and placed again.
    [HttpPost]
    public async Task<IActionResult> PlaceOrders()
    {
        var cart = PurchaseCart.Get(HttpContext.Session);
        if (cart.Count == 0)
            return RedirectToAction(nameof(Cart));

        var placed = new List<int>();
        var errors = new List<string>();
        foreach (var group in cart.GroupBy(l => l.SupplierId).ToList())
        {
            var result = await _orders.CreatePurchaseOrderAsync(
                ActorId,
                new PurchaseOrderDto.Create
                {
                    SupplierId = group.Key,
                    // The same product from the same supplier is one line (the cart already merges them).
                    Items = group
                        .GroupBy(l => l.ProductId)
                        .Select(g => new PurchaseOrderDto.ItemInput { ProductId = g.Key, QuantityOrdered = g.Sum(l => l.Quantity) })
                        .ToList(),
                }
            );
            if (result.Success)
            {
                placed.Add(result.Data);
                cart.RemoveAll(l => l.SupplierId == group.Key);
            }
            else
                errors.Add($"{group.First().SupplierName}: {result.Message}");
        }
        PurchaseCart.Save(HttpContext.Session, cart);

        if (errors.Count > 0)
        {
            Error(string.Join(" ", errors));
            return RedirectToAction(nameof(Cart));
        }
        return placed.Count == 1
            ? RedirectToAction(nameof(Details), new { id = placed[0] })
            : RedirectToAction(nameof(Index));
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
                }
            );
        }

        if (keepQuantities)
            foreach (var line in lines)
                line.Quantity = posted.GetValueOrDefault(line.ProductId);

        model.Lines = lines.OrderByDescending(l => l.LockedPrice).ThenBy(l => l.ProductName).ToList();
    }
}
