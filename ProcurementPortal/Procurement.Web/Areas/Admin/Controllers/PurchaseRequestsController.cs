using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Admin.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Admin.Controllers;

// SystemAdmin: every purchase request in the company, read only.
[Area("Admin")]
[Authorize(Roles = AppRoles.SystemAdmin)]
public class PurchaseRequestsController : PortalController
{
    private readonly IPurchaseRequestService _requests;
    private readonly IUserService _users;

    public PurchaseRequestsController(IPurchaseRequestService requests, IUserService users)
    {
        _requests = requests;
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? status,
        int? employeeId,
        DateTime? from,
        DateTime? to,
        string? search,
        int page = 1
    )
    {
        var model = new AllRequestsViewModel
        {
            Status = status,
            EmployeeId = employeeId,
            From = from,
            To = to,
            Search = search,
        };

        if (from.HasValue && to.HasValue && from > to)
        {
            ModelState.AddModelError(nameof(model.To), "The end date must be on or after the start date.");
            model.Requests = new PagedList<PurchaseRequestDto.ListItem>(
                Enumerable.Empty<PurchaseRequestDto.ListItem>(),
                1
            );
        }
        else
        {
            var result = await _requests.GetAllRequestsPageAsync(
                ActorId,
                new PageQuery(page),
                status,
                employeeId,
                from,
                to,
                search
            );
            model.Requests = PagedList<PurchaseRequestDto.ListItem>.From(result);
        }

        var employees = await _users.GetAllUsersAsync(ActorId, roleId: AppRoles.EmployeeId);
        model.Employees = employees
            .OrderBy(e => e.FullName)
            .Select(e => new SelectListItem(e.FullName, e.UserId.ToString()));
        model.Pager = PagerModel.For(
            model.Requests,
            nameof(Index),
            new
            {
                status,
                employeeId,
                from,
                to,
                search,
            }
        );
        return View(model);
    }
}
