using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Web.Auth;
using Procurement.Web.ErrorHandling;
using Procurement.Web.ViewModels;
using static Procurement.Web.ViewModels.DashboardViewModel;

namespace Procurement.Web.Controllers;

public class HomeController : PortalController
{
    // Dashboard: numbers and shortcuts for the signed-in user's role, all read through the existing services.
    public async Task<IActionResult> Index(
        [FromServices] IUserService users,
        [FromServices] IPurchaseRequestService requests,
        [FromServices] IApprovalService approvals,
        [FromServices] IProductService products,
        [FromServices] IStockService stock,
        [FromServices] IPurchaseOrderService orders
    )
    {
        var me = await users.GetMyProfileAsync(ActorId);
        var model = new DashboardViewModel { RoleLabel = AppRoles.Label(me.RoleName) };

        switch (me.RoleName)
        {
            case AppRoles.SystemAdmin:
            {
                var all = await users.GetAllUsersAsync(ActorId);
                var allRequests = await requests.GetAllRequestsAsync(ActorId);
                model.Stats.Add(
                    new StatTile(
                        "Active managers",
                        all.Count(u => u.IsActive && u.RoleName == AppRoles.Manager),
                        Url.Action("Index", "Users", new { area = "Admin", roleId = AppRoles.ManagerId })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Active employees",
                        all.Count(u => u.IsActive && u.RoleName == AppRoles.Employee),
                        Url.Action("Index", "Users", new { area = "Admin", roleId = AppRoles.EmployeeId })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Deactivated users",
                        all.Count(u => !u.IsActive),
                        Url.Action("Index", "Users", new { area = "Admin", status = "inactive" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Pending requests",
                        allRequests.Count(r => r.Status == "Pending"),
                        Url.Action("Index", "PurchaseRequests", new { area = "Admin", status = "Pending" })
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Create a user",
                        "Add a manager, employee or inventory admin and hand over their temporary password.",
                        Url.Action("Create", "Users", new { area = "Admin" })!
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Manage users",
                        "Search, edit, deactivate or reactivate accounts.",
                        Url.Action("Index", "Users", new { area = "Admin" })!
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "All purchase requests",
                        "Read-only view of every request in the company.",
                        Url.Action("Index", "PurchaseRequests", new { area = "Admin" })!
                    )
                );
                break;
            }
            case AppRoles.InventoryAdmin:
            {
                var productList = await products.GetProductsAsync(ActorId, isActive: true);
                var lowStock = (await stock.GetReorderListAsync(ActorId)).Count; // supplier offers below their reorder level
                var allOrders = await orders.GetPurchaseOrdersAsync(ActorId);
                var openOrders = allOrders.Count(o => o.Status == "Ordered");
                var fulfilledOrders = allOrders.Count(o => o.Status == "Fulfilled");
                model.Stats.Add(
                    new StatTile(
                        "Active products",
                        productList.Count,
                        Url.Action("Index", "Products", new { area = "Inventory" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Offers below reorder level",
                        lowStock,
                        Url.Action("Reorder", "Stock", new { area = "Inventory" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Fulfilled purchase orders",
                        fulfilledOrders,
                        Url.Action("Index", "PurchaseOrders", new { area = "Inventory", status = "Fulfilled" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Open purchase orders",
                        openOrders,
                        Url.Action("Index", "PurchaseOrders", new { area = "Inventory", status = "Ordered" })
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Add a product",
                        "Create a product with its suppliers and prices.",
                        Url.Action("Create", "Products", new { area = "Inventory" })!
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Receive goods",
                        "Mark an open purchase order Fulfilled: its goods are added to stock.",
                        Url.Action("Index", "PurchaseOrders", new { area = "Inventory", status = "Ordered" })!
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Transaction history",
                        "Every stock movement, filterable by product and date.",
                        Url.Action("Transactions", "Stock", new { area = "Inventory" })!
                    )
                );
                break;
            }
            case AppRoles.Manager:
            {
                var pending = (await approvals.GetPendingRequestsForMyTeamAsync(ActorId)).Count;
                var team = await users.GetMyTeamAsync(ActorId);
                var decided = await approvals.GetMyDecisionsAsync(ActorId);
                model.Stats.Add(
                    new StatTile(
                        "Waiting for my approval",
                        pending,
                        Url.Action("Index", "Approvals", new { area = "Manager" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Active team members",
                        team.Count(u => u.IsActive),
                        Url.Action("Index", "Team", new { area = "Manager" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Approved by me",
                        decided.Count(r => r.Status is "Approved" or "Delivered"),
                        Url.Action("History", "Approvals", new { area = "Manager" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Rejected by me",
                        decided.Count(r => r.Status == "Rejected"),
                        Url.Action("History", "Approvals", new { area = "Manager", status = "Rejected" })
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Review requests",
                        "Approve or reject your team's pending purchase requests.",
                        Url.Action("Index", "Approvals", new { area = "Manager" })!
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "My team",
                        "See your employees and deactivate or reactivate them.",
                        Url.Action("Index", "Team", new { area = "Manager" })!
                    )
                );
                break;
            }
            case AppRoles.Employee:
            {
                var mine = await requests.GetMyRequestsAsync(ActorId);
                model.Stats.Add(
                    new StatTile(
                        "Pending",
                        mine.Count(r => r.Status == "Pending"),
                        Url.Action("Index", "Requests", new { area = "Employee", status = "Pending" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Approved",
                        mine.Count(r => r.Status == "Approved"),
                        Url.Action("Index", "Requests", new { area = "Employee", status = "Approved" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Cancelled",
                        mine.Count(r => r.Status == "Cancelled"),
                        Url.Action("Index", "Requests", new { area = "Employee", status = "Cancelled" })
                    )
                );
                model.Stats.Add(
                    new StatTile(
                        "Rejected",
                        mine.Count(r => r.Status == "Rejected"),
                        Url.Action("Index", "Requests", new { area = "Employee", status = "Rejected" })
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Browse the catalog",
                        "See products, suppliers and prices.",
                        Url.Action("Index", "Catalog", new { area = "Employee" })!
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "New purchase request",
                        "Ask your manager to approve items you need.",
                        Url.Action("Create", "Requests", new { area = "Employee" })!
                    )
                );
                model.Links.Add(
                    new QuickLink(
                        "Track my requests",
                        "Status and your manager's decision for each request.",
                        Url.Action("Index", "Requests", new { area = "Employee" })!
                    )
                );
                break;
            }
        }

        model.Links.Add(
            new QuickLink(
                "My profile",
                "Your details and password.",
                Url.Action("Profile", "Account", new { area = "Identity" })!
            )
        );
        return View(model);
    }

    // Shown for exceptions on pages (GlobalExceptionHandler prepares the model) and for empty error
    // responses such as an unknown URL or a missing role (UseStatusCodePagesWithReExecute). Never shows technical details.
    // Re-executed with the original request's method, so it accepts any method and skips the anti-forgery check.
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? statusCode = null)
    {
        if (HttpContext.Items[GlobalExceptionHandler.PageErrorKey] is ErrorViewModel fromException)
        {
            Response.StatusCode = fromException.StatusCode;
            return View(fromException);
        }

        var status = statusCode ?? 500;
        var model = new ErrorViewModel
        {
            StatusCode = status,
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
        };

        switch (status)
        {
            case 400:
                model.Title = "Bad request";
                model.Message = "The request could not be understood. Please go back and try again.";
                break;
            case 401:
                model.Title = "Please sign in";
                model.Message = "You need to sign in to see this page.";
                break;
            case 403:
                model.Title = "Access denied";
                model.Message =
                    "Your role doesn't have permission to open this page. If you think this is a mistake, contact the system administrator.";
                break;
            case 404:
                model.Title = "Page not found";
                model.Message = "The page or record you are looking for doesn't exist or has been moved.";
                break;
        }

        Response.StatusCode = status;
        return View(model);
    }
}
