using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Areas.Employee.Models;
using Procurement.Web.Auth;
using Procurement.Web.Controllers;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Employee.Controllers;

// Employee: raise purchase requests and follow their status and the manager's decision.
[Area("Employee")]
[Authorize(Roles = AppRoles.Employee)]
public class RequestsController : PortalController
{
    private readonly IPurchaseRequestService _requests;
    private readonly IProductService _products;

    public RequestsController(IPurchaseRequestService requests, IProductService products)
    {
        _requests = requests;
        _products = products;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? status, int page = 1)
    {
        var result = await _requests.GetMyRequestsPageAsync(ActorId, new PageQuery(page), status, search);
        var paged = PagedList<PurchaseRequestDto.ListItem>.From(result);
        return View(
            new MyRequestsViewModel
            {
                Search = search,
                Status = status,
                Requests = paged,
                Pager = PagerModel.For(paged, nameof(Index), new { search, status }),
            }
        );
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        return View(await _requests.GetMyRequestByIdAsync(ActorId, id));
    }

    // ---------------------------------------------------------------- Create

    // offer: a ProductSupplierId picked in the catalog, to start the first line with.
    // fromCart: start with the items in the request cart (Cart > Continue to request).
    [HttpGet]
    public async Task<IActionResult> Create(int? offer, bool fromCart = false)
    {
        var cart = fromCart ? RequestCart.Get(HttpContext.Session) : new();
        if (fromCart && cart.Count == 0)
            return RedirectToAction("Index", "Cart");

        var model = new RequestFormViewModel
        {
            RequiredDate = DateTime.Today.AddDays(7),
            FromCart = fromCart,
            Items = fromCart
                ? cart.Select(l => new RequestLineInput { ProductSupplierId = l.ProductSupplierId, Quantity = l.Quantity })
                    .ToList()
                : new() { new RequestLineInput { ProductSupplierId = offer, Quantity = 1 } },
        };
        await FillOffersAsync(model);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(RequestFormViewModel model)
    {
        model.RequestId = null;
        if (ModelState.IsValid)
        {
            var result = await _requests.CreateRequestAsync(
                ActorId,
                new PurchaseRequestDto.Create
                {
                    RequiredDate = DateOnly.FromDateTime(model.RequiredDate!.Value),
                    Description = model.Description,
                    Items = model.ToItems(),
                }
            );
            if (result.Success)
            {
                if (model.FromCart)
                    RequestCart.Save(HttpContext.Session, new()); // the cart became this request
                Success(result.Message);
                return RedirectToAction(nameof(Details), new { id = result.Data });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        await FillOffersAsync(model);
        return View("Form", model);
    }

    // ---------------------------------------------------------------- Edit (Pending only: the lines and description)

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var request = await _requests.GetMyRequestByIdAsync(ActorId, id);
        if (request.Status != "Pending")
        {
            Error($"Request {request.RequestNumber} is {request.Status} and can no longer be changed.");
            return RedirectToAction(nameof(Details), new { id });
        }

        var model = new RequestFormViewModel
        {
            RequestId = id,
            RequestNumber = request.RequestNumber,
            RequiredDate = request.RequiredDate.ToDateTime(TimeOnly.MinValue),
            Description = request.Description,
            Items = request
                .Items.Select(i => new RequestLineInput
                {
                    ProductSupplierId = i.ProductSupplierId,
                    Quantity = i.Quantity,
                })
                .ToList(),
        };
        await FillOffersAsync(model, request);
        return View("Form", model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, RequestFormViewModel model)
    {
        var request = await _requests.GetMyRequestByIdAsync(ActorId, id);
        model.RequestId = id;
        model.RequestNumber = request.RequestNumber;
        model.RequiredDate = request.RequiredDate.ToDateTime(TimeOnly.MinValue);
        ModelState.Remove(nameof(model.RequiredDate));

        if (ModelState.IsValid)
        {
            var result = await _requests.UpdateRequestAsync(
                ActorId,
                id,
                // An empty description box removes the description ("" rather than null, which would keep it).
                new PurchaseRequestDto.Update { Items = model.ToItems(), Description = model.Description ?? string.Empty }
            );
            if (result.Success)
            {
                Success(result.Message);
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        await FillOffersAsync(model, request);
        return View("Form", model);
    }

    // ---------------------------------------------------------------- Cancel

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        ShowResult(await _requests.CancelRequestAsync(ActorId, id));
        return RedirectToAction(nameof(Details), new { id });
    }

    // The orderable offers, plus (when editing) offers already on the request that are no longer in the catalog,
    // so its existing lines can still be shown.
    private async Task FillOffersAsync(RequestFormViewModel model, PurchaseRequestDto.Details? existing = null)
    {
        var catalog = await _products.GetEmployeeCatalogAsync(ActorId);
        model.Offers = catalog
            .Select(c => new OfferOption(
                c.ProductSupplierId,
                c.ProductName,
                c.SupplierName,
                c.SupplierPrice,
                c.IsPreferred,
                c.InStock,
                c.CategoryName
            ))
            .ToList();

        if (existing is not null)
            foreach (
                var line in existing.Items.Where(l => model.Offers.All(o => o.ProductSupplierId != l.ProductSupplierId))
            )
                model.Offers.Add(
                    new OfferOption(
                        line.ProductSupplierId,
                        line.ProductName,
                        line.SupplierName,
                        line.UnitPrice,
                        false,
                        true,
                        "On this request"
                    )
                );

        model.Offers = model
            .Offers.OrderBy(o => o.ProductName)
            .ThenByDescending(o => o.IsPreferred)
            .ThenBy(o => o.Price)
            .ToList();
    }
}
