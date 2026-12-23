using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Web.Areas.Employee.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;

namespace Procurement.Web.Areas.Employee.Controllers;

// Employee: the request cart (session only). Items are added from the catalog; "Continue to request"
// opens the New purchase request form with the cart's items, where the required date and description are
// filled in and the request is submitted. The cart is emptied once that request is created.
[Area("Employee")]
[Authorize(Roles = AppRoles.Employee)]
public class CartController : PortalController
{
    private readonly IProductService _products;

    public CartController(IProductService products)
    {
        _products = products;
    }

    // Each line is checked against the catalog, which only lists active products from active suppliers'
    // active offers: anything deactivated since it was added, or out of stock, is flagged.
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var lines = RequestCart.Get(HttpContext.Session);
        var problems = new Dictionary<int, string>();
        if (lines.Count > 0)
        {
            var catalog = (await _products.GetEmployeeCatalogAsync(ActorId)).ToDictionary(i => i.ProductSupplierId);
            foreach (var l in lines)
            {
                if (!catalog.TryGetValue(l.ProductSupplierId, out var item))
                    problems[l.ProductSupplierId] = "No longer available";
                else if (!item.InStock)
                    problems[l.ProductSupplierId] = "Out of stock";
            }
        }
        return View(new RequestCartViewModel { Lines = lines, Problems = problems });
    }

    // "Add to cart" on a catalog row. Goes back to the catalog page it came from.
    [HttpPost]
    public async Task<IActionResult> Add(int productSupplierId, int? quantity, string? returnUrl)
    {
        var back = Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action("Index", "Catalog")!;
        if (quantity is null or < 1 or > 100000)
        {
            Error("Enter a quantity between 1 and 100,000.");
            return LocalRedirect(back);
        }

        // Price and names come from the catalog, never from the form.
        var offer = (await _products.GetEmployeeCatalogAsync(ActorId))
            .FirstOrDefault(i => i.ProductSupplierId == productSupplierId);
        if (offer is null || !offer.InStock)
        {
            Error("This item can't be requested right now. It may be out of stock or no longer offered.");
            return LocalRedirect(back);
        }

        RequestCart.Add(
            HttpContext.Session,
            new RequestCartLine
            {
                ProductSupplierId = offer.ProductSupplierId,
                ProductName = offer.ProductName,
                SKU = offer.SKU,
                SupplierName = offer.SupplierName,
                UnitPrice = offer.SupplierPrice,
                Quantity = quantity.Value,
            }
        );
        Success($"{quantity} × {offer.ProductName} ({offer.SupplierName}) added to your cart.");
        return LocalRedirect(back);
    }

    // One line's quantity. The cart page posts it on its own when a quantity is changed.
    [HttpPost]
    public IActionResult Update(int productSupplierId, int? quantity)
    {
        if (quantity is null or < 1 or > 100000)
        {
            Error("Quantities must be between 1 and 100,000. Use Remove to take an item out of the cart.");
            return RedirectToAction(nameof(Index));
        }
        var cart = RequestCart.Get(HttpContext.Session);
        var line = cart.FirstOrDefault(l => l.ProductSupplierId == productSupplierId);
        if (line is not null)
        {
            line.Quantity = quantity.Value;
            RequestCart.Save(HttpContext.Session, cart);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Remove(int productSupplierId)
    {
        var cart = RequestCart.Get(HttpContext.Session);
        cart.RemoveAll(l => l.ProductSupplierId == productSupplierId);
        RequestCart.Save(HttpContext.Session, cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Empty()
    {
        RequestCart.Save(HttpContext.Session, new());
        return RedirectToAction(nameof(Index));
    }
}
