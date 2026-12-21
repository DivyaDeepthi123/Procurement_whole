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

// InventoryAdmin: products and their supplier offers (ProductSupplier rows: price, preferred supplier,
// stock and reorder level per supplier), plus the product-wide reorder level. Products are never deleted: deactivated and reactivated.
[Area("Inventory")]
[Authorize(Roles = AppRoles.InventoryAdmin)]
public class ProductsController : PortalController
{
    private readonly IProductService _products;
    private readonly ICategoryService _categories;
    private readonly ISupplierService _suppliers;
    private readonly IStockService _stock;

    public ProductsController(
        IProductService products,
        ICategoryService categories,
        ISupplierService suppliers,
        IStockService stock
    )
    {
        _products = products;
        _categories = categories;
        _suppliers = suppliers;
        _stock = stock;
    }

    // ---------------------------------------------------------------- List and details

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? status, bool lowStock = false, int page = 1)
    {
        bool? isActive = status switch
        {
            "active" => true,
            "inactive" => false,
            _ => null,
        };
        var result = await _products.GetProductsPageAsync(
            ActorId,
            new PageQuery(page),
            search,
            isActive,
            lowStockOnly: lowStock
        );
        var paged = PagedList<ProductDto.ListItem>.From(result);
        return View(
            new ProductListViewModel
            {
                Search = search,
                Status = status,
                LowStockOnly = lowStock,
                Products = paged,
                Pager = PagerModel.For(
                    paged,
                    nameof(Index),
                    new
                    {
                        search,
                        status,
                        lowStock = lowStock ? "true" : null,
                    }
                ),
            }
        );
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        return View(await BuildDetailsAsync(id, new AddOfferViewModel()));
    }

    // ---------------------------------------------------------------- Create / edit

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new ProductFormViewModel { Suppliers = { new SupplierOfferInput { IsPreferred = true } } };
        await FillListsAsync(model);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(ProductFormViewModel model)
    {
        model.ProductId = null;
        if (ModelState.IsValid)
        {
            var result = await _products.CreateProductAsync(
                ActorId,
                new ProductDto.Create
                {
                    ProductName = model.ProductName,
                    SKU = model.SKU,
                    CategoryId = model.CategoryId ?? 0,
                    ReorderLevel = model.ReorderLevel ?? 0,
                    // Each supplier starts with the product's reorder level as its own; change it per offer later.
                    Suppliers = model
                        .Suppliers.Select(s => new ProductDto.SupplierOffer
                        {
                            SupplierId = s.SupplierId ?? 0,
                            SupplierPrice = s.SupplierPrice ?? 0,
                            IsPreferred = s.IsPreferred,
                            ReorderLevel = model.ReorderLevel ?? 0,
                        })
                        .ToList(),
                }
            );
            if (result.Success)
            {
                Success(result.Message);
                return RedirectToAction(nameof(Details), new { id = result.Data });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        await FillListsAsync(model);
        return View("Form", model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await _products.GetProductByIdAsync(ActorId, id);
        var model = new ProductFormViewModel
        {
            ProductId = p.ProductId,
            ProductName = p.ProductName,
            SKU = p.SKU,
            CategoryId = p.CategoryId,
            ReorderLevel = p.ReorderLevel,
        };
        await FillListsAsync(model, p.CategoryId, p.CategoryName);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, ProductFormViewModel model)
    {
        model.ProductId = id;
        if (ModelState.IsValid)
        {
            var result = await _products.UpdateProductAsync(
                ActorId,
                id,
                new ProductDto.Update
                {
                    ProductName = model.ProductName,
                    SKU = model.SKU,
                    CategoryId = model.CategoryId ?? 0,
                    ReorderLevel = model.ReorderLevel,
                }
            );
            if (result.Success || result.Error == ServiceErrors.NotFound)
            {
                ShowResult(result);
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        var current = await _products.GetProductByIdAsync(ActorId, id);
        await FillListsAsync(model, current.CategoryId, current.CategoryName);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Deactivate(int id, string? returnUrl)
    {
        ShowResult(await _products.DeactivateProductAsync(ActorId, id));
        return Back(returnUrl, id);
    }

    [HttpPost]
    public async Task<IActionResult> Reactivate(int id, string? returnUrl)
    {
        ShowResult(await _products.ReactivateProductAsync(ActorId, id));
        return Back(returnUrl, id);
    }

    // ---------------------------------------------------------------- Supplier offers (ProductSupplier rows)

    [HttpPost]
    public async Task<IActionResult> AddSupplier(int id, [Bind(Prefix = "AddOffer")] AddOfferViewModel input)
    {
        if (!ModelState.IsValid)
            return View(nameof(Details), await BuildDetailsAsync(id, input));

        var result = await _products.AddSupplierToProductAsync(
            ActorId,
            id,
            new ProductDto.SupplierOffer
            {
                SupplierId = input.SupplierId ?? 0,
                SupplierPrice = input.SupplierPrice ?? 0,
                IsPreferred = input.IsPreferred,
                ReorderLevel = input.ReorderLevel ?? 0,
            }
        );
        if (!result.Success && result.Error != ServiceErrors.NotFound)
        {
            ModelState.AddModelError("AddOffer", result.Message);
            return View(nameof(Details), await BuildDetailsAsync(id, input));
        }
        ShowResult(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> EditOffer(int id, int offerId)
    {
        var (product, offer) = await FindOfferAsync(id, offerId);
        return View(
            new EditOfferViewModel
            {
                ProductSupplierId = offer.ProductSupplierId,
                ProductId = product.ProductId,
                ProductName = product.ProductName,
                SupplierName = offer.SupplierName,
                IsPreferred = offer.IsPreferred,
                QuantityInStock = offer.QuantityInStock,
                SupplierPrice = offer.SupplierPrice,
                ReorderLevel = offer.ReorderLevel,
            }
        );
    }

    [HttpPost]
    public async Task<IActionResult> EditOffer(int id, int offerId, EditOfferViewModel model)
    {
        var (product, offer) = await FindOfferAsync(id, offerId);
        model.ProductSupplierId = offer.ProductSupplierId;
        model.ProductId = product.ProductId;
        model.ProductName = product.ProductName;
        model.SupplierName = offer.SupplierName;
        model.IsPreferred = offer.IsPreferred;
        model.QuantityInStock = offer.QuantityInStock;
        if (!ModelState.IsValid)
            return View(model);

        var result = await _products.UpdatePriceAndReorderLevelAsync(
            ActorId,
            offerId,
            new ProductDto.PriceAndReorder
            {
                SupplierPrice = model.SupplierPrice ?? 0,
                ReorderLevel = model.ReorderLevel ?? 0,
            }
        );
        if (!result.Success && result.Error != ServiceErrors.NotFound)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }
        ShowResult(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> DeactivateOffer(int id, int offerId)
    {
        await FindOfferAsync(id, offerId);
        ShowResult(await _products.DeactivateProductSupplierAsync(ActorId, offerId));
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetPreferred(int id, int offerId)
    {
        await FindOfferAsync(id, offerId);
        ShowResult(await _products.SetPreferredSupplierAsync(ActorId, offerId));
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------------- Helpers

    private async Task<(ProductDto.Details Product, ProductDto.OfferItem Offer)> FindOfferAsync(
        int productId,
        int offerId
    )
    {
        var product = await _products.GetProductByIdAsync(ActorId, productId);
        var offer =
            product.Suppliers.FirstOrDefault(s => s.ProductSupplierId == offerId)
            ?? throw new KeyNotFoundException("This supplier offer was not found on the product.");
        return (product, offer);
    }

    private async Task<ProductDetailsViewModel> BuildDetailsAsync(int id, AddOfferViewModel addOffer)
    {
        var product = await _products.GetProductByIdAsync(ActorId, id);
        var activeOfferSuppliers = product.Suppliers.Where(s => s.IsActive).Select(s => s.SupplierId).ToHashSet();
        var suppliers = await _suppliers.GetSuppliersAsync(ActorId, isActive: true);
        var transactions = await _stock.GetTransactionsAsync(ActorId, productId: id);
        return new ProductDetailsViewModel
        {
            Product = product,
            AddOffer = addOffer,
            AvailableSuppliers = suppliers
                .Where(s => !activeOfferSuppliers.Contains(s.SupplierId))
                .OrderBy(s => s.SupplierName)
                .ToList(),
            RecentTransactions = transactions.Take(10).ToList(),
        };
    }

    // Only active categories can be chosen; an inactive category the product already has stays in the list.
    private async Task FillListsAsync(
        ProductFormViewModel model,
        int? currentCategoryId = null,
        string? currentCategoryName = null
    )
    {
        var categories = (await _categories.GetCategoriesAsync(ActorId, isActive: true))
            .Select(c => new SelectListItem(c.CategoryName, c.CategoryId.ToString()))
            .ToList();
        if (currentCategoryId.HasValue && categories.All(c => c.Value != currentCategoryId.Value.ToString()))
            categories.Add(new SelectListItem($"{currentCategoryName} (inactive)", currentCategoryId.Value.ToString()));
        model.Categories = categories;
        if (!model.IsEdit)
            model.SupplierOptions = (await _suppliers.GetSuppliersAsync(ActorId, isActive: true))
                .OrderBy(s => s.SupplierName)
                .ToList();
    }

    private IActionResult Back(string? returnUrl, int id)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Details), new { id });
    }
}
