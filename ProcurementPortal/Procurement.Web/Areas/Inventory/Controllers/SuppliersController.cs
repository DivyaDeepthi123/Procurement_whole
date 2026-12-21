using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Inventory.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Inventory.Controllers;

// InventoryAdmin: suppliers. Never deleted: deactivated (IsActive = false) and reactivated.
[Area("Inventory")]
[Authorize(Roles = AppRoles.InventoryAdmin)]
public class SuppliersController : PortalController
{
    private readonly ISupplierService _suppliers;

    public SuppliersController(ISupplierService suppliers)
    {
        _suppliers = suppliers;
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
        var result = await _suppliers.GetSuppliersPageAsync(ActorId, new PageQuery(page), search, isActive);
        var paged = PagedList<SupplierDto.ListItem>.From(result);
        return View(
            new SupplierListViewModel
            {
                Search = search,
                Status = status,
                Suppliers = paged,
                Pager = PagerModel.For(paged, nameof(Index), new { search, status }),
            }
        );
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        return View(await _suppliers.GetSupplierByIdAsync(ActorId, id));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new SupplierFormViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Create(SupplierFormViewModel model)
    {
        model.SupplierId = null;
        if (!ModelState.IsValid)
            return View("Form", model);

        var result = await _suppliers.CreateSupplierAsync(
            ActorId,
            new SupplierDto.Create
            {
                SupplierName = model.SupplierName,
                ContactPerson = model.ContactPerson,
                Email = model.Email,
                Phone = model.Phone,
                Address = model.Address,
            }
        );
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View("Form", model);
        }
        Success(result.Message);
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var s = await _suppliers.GetSupplierByIdAsync(ActorId, id);
        return View(
            "Form",
            new SupplierFormViewModel
            {
                SupplierId = s.SupplierId,
                SupplierName = s.SupplierName,
                ContactPerson = s.ContactPerson,
                Email = s.Email,
                Phone = s.Phone,
                Address = s.Address,
            }
        );
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, SupplierFormViewModel model)
    {
        model.SupplierId = id;
        if (!ModelState.IsValid)
            return View("Form", model);

        var result = await _suppliers.UpdateSupplierAsync(
            ActorId,
            id,
            new SupplierDto.Update
            {
                SupplierName = model.SupplierName,
                ContactPerson = model.ContactPerson,
                Email = model.Email,
                Phone = model.Phone,
                Address = model.Address,
            }
        );
        if (!result.Success && result.Error != ServiceErrors.NotFound)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View("Form", model);
        }
        ShowResult(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Deactivate(int id, string? returnUrl)
    {
        ShowResult(await _suppliers.DeactivateSupplierAsync(ActorId, id));
        return Back(returnUrl, id);
    }

    [HttpPost]
    public async Task<IActionResult> Reactivate(int id, string? returnUrl)
    {
        ShowResult(await _suppliers.ReactivateSupplierAsync(ActorId, id));
        return Back(returnUrl, id);
    }

    private IActionResult Back(string? returnUrl, int id)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Details), new { id });
    }
}
