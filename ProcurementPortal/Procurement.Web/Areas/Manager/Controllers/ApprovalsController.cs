using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Manager.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Manager.Controllers;

// Manager: review the team's purchase requests, approve or reject them.
[Area("Manager")]
[Authorize(Roles = AppRoles.Manager)]
public class ApprovalsController : PortalController
{
    private readonly IApprovalService _approvals;

    public ApprovalsController(IApprovalService approvals)
    {
        _approvals = approvals;
    }

    // Pending requests from the manager's own employees, oldest first.
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        var list = await _approvals.GetPendingRequestsForMyTeamAsync(ActorId);
        var filtered = Filter(list, search, null);
        var paged = new PagedList<PurchaseRequestDto.ListItem>(filtered, page);
        return View(
            new ApprovalListViewModel
            {
                Search = search,
                Requests = paged,
                Pager = PagerModel.For(paged, nameof(Index), new { search }),
            }
        );
    }

    // Requests this manager approved or rejected, newest decision first.
    [HttpGet]
    public async Task<IActionResult> History(string? search, string? status, int page = 1)
    {
        var list = await _approvals.GetMyDecisionsAsync(ActorId);
        var filtered = Filter(list, search, status);
        var paged = new PagedList<PurchaseRequestDto.ListItem>(filtered, page);
        return View(
            new ApprovalListViewModel
            {
                Search = search,
                Status = status,
                Requests = paged,
                Pager = PagerModel.For(paged, nameof(History), new { search, status }),
            }
        );
    }

    // Every request of the manager's team in any status (cancelled and delivered included), newest first.
    [HttpGet]
    public async Task<IActionResult> Team(string? search, string? status, int page = 1)
    {
        var result = await _approvals.GetTeamRequestsAsync(ActorId, new PageQuery(page), status, search);
        var paged = PagedList<PurchaseRequestDto.ListItem>.From(result);
        return View(
            new ApprovalListViewModel
            {
                Search = search,
                Status = status,
                Requests = paged,
                Pager = PagerModel.For(paged, nameof(Team), new { search, status }),
            }
        );
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        return View(
            new ApprovalDetailsViewModel { Request = await _approvals.GetRequestForApprovalAsync(ActorId, id) }
        );
    }

    [HttpPost]
    public async Task<IActionResult> Approve(int id, ApproveInput input)
    {
        if (!ModelState.IsValid)
            return await DetailsWithErrorsAsync(id, input.ApproveComments, null);

        var result = await _approvals.ApproveAsync(
            ActorId,
            id,
            new ApprovalDto.Decision { Comments = input.ApproveComments }
        );
        ShowResult(result);
        return result.Success ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Reject(int id, RejectInput input)
    {
        if (!ModelState.IsValid)
            return await DetailsWithErrorsAsync(id, null, input.RejectComments);

        var result = await _approvals.RejectAsync(
            ActorId,
            id,
            new ApprovalDto.Decision { Comments = input.RejectComments }
        );
        if (!result.Success && result.Error == ServiceErrors.Validation)
        {
            ModelState.AddModelError(nameof(RejectInput.RejectComments), result.Message);
            return await DetailsWithErrorsAsync(id, null, input.RejectComments);
        }

        ShowResult(result);
        return result.Success ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    private async Task<IActionResult> DetailsWithErrorsAsync(int id, string? approveComments, string? rejectComments)
    {
        return View(
            nameof(Details),
            new ApprovalDetailsViewModel
            {
                Request = await _approvals.GetRequestForApprovalAsync(ActorId, id),
                ApproveComments = approveComments,
                RejectComments = rejectComments,
            }
        );
    }

    private static IEnumerable<PurchaseRequestDto.ListItem> Filter(
        IEnumerable<PurchaseRequestDto.ListItem> list,
        string? search,
        string? status
    )
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            list = list.Where(r =>
                r.RequestNumber.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.EmployeeName.Contains(term, StringComparison.OrdinalIgnoreCase)
            );
        }
        if (!string.IsNullOrEmpty(status))
            list =
                status == "Approved"
                    ? list.Where(r => r.Status is "Approved" or "Delivered")
                    : list.Where(r => r.Status == status);
        return list;
    }
}
