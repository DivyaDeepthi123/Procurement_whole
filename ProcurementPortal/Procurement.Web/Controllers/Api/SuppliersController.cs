using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// InventoryAdmin: suppliers.
[Route("api/suppliers")]
[Authorize(Roles = ApiRoles.InventoryAdmin)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class SuppliersController : ApiControllerBase
{
    private readonly ISupplierService _suppliers;

    public SuppliersController(ISupplierService suppliers)
    {
        _suppliers = suppliers;
    }

    /// <summary>Creates a supplier. data = the new SupplierId.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(SupplierDto.Create dto)
    {
        return this.ToCreatedResult(await _suppliers.CreateSupplierAsync(ActorId, dto));
    }

    /// <summary>Lists suppliers. Optional filters: search (name, contact person, email), isActive.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] bool? isActive)
    {
        var suppliers = await _suppliers.GetSuppliersAsync(ActorId, search, isActive);
        return this.Success($"{suppliers.Count} supplier(s).", suppliers);
    }

    /// <summary>Returns one supplier with the products it offers.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id)
    {
        return this.Success("Supplier details.", await _suppliers.GetSupplierByIdAsync(ActorId, id));
    }

    /// <summary>Updates a supplier's name, contact person, email, phone and address.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, SupplierDto.Update dto)
    {
        return this.ToActionResult(await _suppliers.UpdateSupplierAsync(ActorId, id, dto));
    }

    /// <summary>Deactivates a supplier.</summary>
    [HttpPatch("{id:int}/deactivate")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Deactivate(int id)
    {
        return this.ToActionResult(await _suppliers.DeactivateSupplierAsync(ActorId, id));
    }

    /// <summary>Reactivates a supplier.</summary>
    [HttpPatch("{id:int}/reactivate")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reactivate(int id)
    {
        return this.ToActionResult(await _suppliers.ReactivateSupplierAsync(ActorId, id));
    }
}
