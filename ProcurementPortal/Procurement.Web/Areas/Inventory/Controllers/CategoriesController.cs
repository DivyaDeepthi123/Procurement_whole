using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Inventory.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Inventory.Controllers;

// InventoryAdmin: product categories. Never deleted: deactivated (can't be chosen for products) and reactivated.
[Area("Inventory")]
[Authorize(Roles = AppRoles.InventoryAdmin)]
public class CategoriesController : PortalController
{
    private readonly ICategoryService _categories;

    public CategoriesController(ICategoryService categories)
    {
        _categories = categories;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? status, int page = 1)
    {
        bool? isActive = status switch
        {
            "active" => true,
            "inactive" => false,
            _ => null,
        };
        var list = await _categories.GetCategoriesAsync(ActorId, search, isActive);
        var paged = new PagedList<CategoryDto.ListItem>(
            list.OrderByDescending(c => c.IsActive).ThenBy(c => c.CategoryName),
            page
        );
        return View(
            new CategoryListViewModel
            {
                Search = search,
                Status = status,
                Categories = paged,
                Pager = PagerModel.For(paged, nameof(Index), new { search, status }),
            }
        );
    }

    [HttpPost]
    public async Task<IActionResult> Deactivate(int id, string? returnUrl)
    {
        ShowResult(await _categories.DeactivateCategoryAsync(ActorId, id));
        return RedirectToLocal(returnUrl, Url.Action(nameof(Index))!);
    }

    [HttpPost]
    public async Task<IActionResult> Reactivate(int id, string? returnUrl)
    {
        ShowResult(await _categories.ReactivateCategoryAsync(ActorId, id));
        return RedirectToLocal(returnUrl, Url.Action(nameof(Index))!);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new CategoryFormViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Create(CategoryFormViewModel model)
    {
        model.CategoryId = null;
        if (!ModelState.IsValid)
            return View("Form", model);

        var result = await _categories.CreateCategoryAsync(
            ActorId,
            new CategoryDto.Save { CategoryName = model.CategoryName }
        );
        if (!result.Success)
        {
            ModelState.AddModelError(nameof(model.CategoryName), result.Message);
            return View("Form", model);
        }
        Success(result.Message);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await _categories.GetCategoryByIdAsync(ActorId, id);
        return View("Form", new CategoryFormViewModel { CategoryId = c.CategoryId, CategoryName = c.CategoryName });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, CategoryFormViewModel model)
    {
        model.CategoryId = id;
        if (!ModelState.IsValid)
            return View("Form", model);

        var result = await _categories.UpdateCategoryAsync(
            ActorId,
            id,
            new CategoryDto.Save { CategoryName = model.CategoryName }
        );
        if (!result.Success && result.Error != ServiceErrors.NotFound)
        {
            ModelState.AddModelError(nameof(model.CategoryName), result.Message);
            return View("Form", model);
        }
        ShowResult(result);
        return RedirectToAction(nameof(Index));
    }
}
