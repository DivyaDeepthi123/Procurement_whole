using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Employee.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Employee.Controllers;

// Employee: the product catalog, one row per supplier offer with its price. Never shows stock quantities.
[Area("Employee")]
[Authorize(Roles = AppRoles.Employee)]
public class CatalogController : PortalController
{
    private readonly IProductService _products;

    public CatalogController(IProductService products)
    {
        _products = products;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? category, string? supplier, int page = 1)
    {
        var all = await _products.GetEmployeeCatalogAsync(ActorId);

        IEnumerable<ProductDto.CatalogItem> items = all;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            items = items.Where(i =>
                i.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.SKU.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.SupplierName.Contains(term, StringComparison.OrdinalIgnoreCase)
            );
        }
        if (!string.IsNullOrEmpty(category))
            items = items.Where(i => i.CategoryName == category);
        if (!string.IsNullOrEmpty(supplier))
            items = items.Where(i => i.SupplierName == supplier);

        var ordered = items
            .OrderBy(i => i.ProductName)
            .ThenByDescending(i => i.IsPreferred)
            .ThenBy(i => i.SupplierPrice);
        var paged = new PagedList<ProductDto.CatalogItem>(ordered, page, 15);
        return View(
            new CatalogViewModel
            {
                Search = search,
                Category = category,
                Supplier = supplier,
                Categories = all.Select(i => i.CategoryName).Distinct().OrderBy(c => c).ToList(),
                Suppliers = all.Select(i => i.SupplierName).Distinct().OrderBy(s => s).ToList(),
                Items = paged,
                Pager = PagerModel.For(
                    paged,
                    nameof(Index),
                    new
                    {
                        search,
                        category,
                        supplier,
                    }
                ),
            }
        );
    }
}
