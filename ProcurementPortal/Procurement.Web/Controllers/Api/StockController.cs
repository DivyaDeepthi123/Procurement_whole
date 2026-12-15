using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// InventoryAdmin: stock.
[Route("api/stock")]
[Authorize(Roles = ApiRoles.InventoryAdmin)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class StockController : ApiControllerBase
{
    private readonly IStockService _stock;

    public StockController(IStockService stock) => _stock = stock;

    /// <summary>Records goods received for one supplier offer against an Ordered purchase order.</summary>
    [HttpPost("offers/{productSupplierId:int}/stock-in")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordStockIn(int productSupplierId, StockDto.StockIn dto) =>
        this.ToActionResult(await _stock.RecordStockInAsync(ActorId, productSupplierId, dto));

    /// <summary>Active offers whose product is below its reorder level.</summary>
    [HttpGet("reorder-list")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReorderList()
    {
        var items = await _stock.GetReorderListAsync(ActorId);
        return this.Success($"{items.Count} item(s) below the reorder level.", items);
    }

    /// <summary>Stock movements, newest first. Optional filters: from, to (dates, to includes the whole day), productId.</summary>
    [HttpGet("transactions")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTransactions([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int? productId)
    {
        var transactions = await _stock.GetTransactionsAsync(ActorId, from, to, productId);
        return this.Success($"{transactions.Count} transaction(s).", transactions);
    }
}
