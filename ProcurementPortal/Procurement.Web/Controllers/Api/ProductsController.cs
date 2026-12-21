using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// InventoryAdmin: products and their supplier offers. Any logged-in user: the catalog.
[Route("api/products")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class ProductsController : ApiControllerBase
{
    private readonly IProductService _products;

    public ProductsController(IProductService products)
    {
        _products = products;
    }

    // ---------------------------------------------------------------- Any logged-in user

    /// <summary>Any logged-in user: orderable offers (active product, supplier and offer) with price and InStock, never the quantity.</summary>
    [HttpGet("catalog")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCatalog()
    {
        var items = await _products.GetEmployeeCatalogAsync(ActorId);
        return this.Success($"{items.Count} item(s) in the catalog.", items);
    }

    // ---------------------------------------------------------------- InventoryAdmin: products

    /// <summary>InventoryAdmin: creates a product with its supplier offers. data = the new ProductId.</summary>
    [HttpPost]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(ProductDto.Create dto)
    {
        return this.ToCreatedResult(await _products.CreateProductAsync(ActorId, dto));
    }

    /// <summary>InventoryAdmin: lists products. Optional filters: search (name or SKU), isActive.</summary>
    [HttpGet]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] bool? isActive)
    {
        var products = await _products.GetProductsAsync(ActorId, search, isActive);
        return this.Success($"{products.Count} product(s).", products);
    }

    /// <summary>InventoryAdmin: returns one product with all its supplier offers.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id)
    {
        return this.Success("Product details.", await _products.GetProductByIdAsync(ActorId, id));
    }

    /// <summary>InventoryAdmin: updates a product's name, SKU and category.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, ProductDto.Update dto)
    {
        return this.ToActionResult(await _products.UpdateProductAsync(ActorId, id, dto));
    }

    /// <summary>InventoryAdmin: deactivates a product.</summary>
    [HttpPost("{id:int}/deactivate")]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Deactivate(int id)
    {
        return this.ToActionResult(await _products.DeactivateProductAsync(ActorId, id));
    }

    /// <summary>InventoryAdmin: reactivates a product.</summary>
    [HttpPost("{id:int}/reactivate")]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reactivate(int id)
    {
        return this.ToActionResult(await _products.ReactivateProductAsync(ActorId, id));
    }

    // ---------------------------------------------------------------- InventoryAdmin: supplier offers

    /// <summary>InventoryAdmin: adds a supplier offer to a product (reactivates an earlier one). data = the ProductSupplierId.</summary>
    [HttpPost("{id:int}/suppliers")]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddSupplier(int id, ProductDto.SupplierOffer dto)
    {
        return this.ToCreatedResult(await _products.AddSupplierToProductAsync(ActorId, id, dto));
    }

    /// <summary>InventoryAdmin: sets an offer's price and its product's reorder level.</summary>
    [HttpPut("offers/{productSupplierId:int}")]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePriceAndReorderLevel(int productSupplierId, ProductDto.PriceAndReorder dto)
    {
        return this.ToActionResult(await _products.UpdatePriceAndReorderLevelAsync(ActorId, productSupplierId, dto));
    }

    /// <summary>InventoryAdmin: deactivates a supplier offer.</summary>
    [HttpPost("offers/{productSupplierId:int}/set-preferred")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetPreferred(int productSupplierId)
    {
        return this.ToActionResult(await _products.SetPreferredSupplierAsync(ActorId, productSupplierId));
    }

    [HttpPost("offers/{productSupplierId:int}/deactivate")]
    [Authorize(Roles = ApiRoles.InventoryAdmin)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeactivateOffer(int productSupplierId)
    {
        return this.ToActionResult(await _products.DeactivateProductSupplierAsync(ActorId, productSupplierId));
    }
}
