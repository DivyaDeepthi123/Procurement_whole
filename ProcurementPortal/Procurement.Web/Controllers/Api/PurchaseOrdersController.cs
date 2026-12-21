using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// InventoryAdmin: orders placed with suppliers.
[Route("api/purchase-orders")]
[Authorize(Roles = ApiRoles.InventoryAdmin)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class PurchaseOrdersController : ApiControllerBase
{
    private readonly IPurchaseOrderService _orders;

    public PurchaseOrdersController(IPurchaseOrderService orders)
    {
        _orders = orders;
    }

    /// <summary>Places an order with one supplier; prices are copied from the offers and locked. data = the new PurchaseOrderId.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(PurchaseOrderDto.Create dto)
    {
        return this.ToCreatedResult(await _orders.CreatePurchaseOrderAsync(ActorId, dto));
    }

    /// <summary>Lists orders, newest first. Optional filters: status, supplierId, from, to (dates on CreatedAt).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status,
        [FromQuery] int? supplierId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to
    )
    {
        var orders = await _orders.GetPurchaseOrdersAsync(ActorId, status, supplierId, from, to);
        return this.Success($"{orders.Count} purchase order(s).", orders);
    }

    /// <summary>Returns one order with its items (locked prices and quantities received).</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id)
    {
        return this.Success("Purchase order details.", await _orders.GetPurchaseOrderByIdAsync(ActorId, id));
    }

    /// <summary>Replaces the item list of an Ordered order (existing lines keep their locked price).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, PurchaseOrderDto.Update dto)
    {
        return this.ToActionResult(await _orders.UpdatePurchaseOrderAsync(ActorId, id, dto));
    }

    /// <summary>Cancels an Ordered order.</summary>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(int id)
    {
        return this.ToActionResult(await _orders.CancelPurchaseOrderAsync(ActorId, id));
    }

    /// <summary>Receives everything still due on an Ordered order into stock and marks it Fulfilled (all or nothing).</summary>
    [HttpPost("{id:int}/receive")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Receive(int id)
    {
        return this.ToActionResult(await _orders.ReceivePurchaseOrderAsync(ActorId, id));
    }

    /// <summary>Products below their reorder level, grouped by supplier, with a suggested quantity. Creates nothing.</summary>
    [HttpGet("reorder-suggestions")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReorderSuggestions()
    {
        var suggestions = await _orders.GetReorderSuggestionsAsync(ActorId);
        return this.Success($"{suggestions.Count} supplier(s) with products to reorder.", suggestions);
    }
}
