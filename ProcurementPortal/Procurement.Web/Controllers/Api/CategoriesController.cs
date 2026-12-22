using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Procurement.Business.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Web.Api.Auth;
using Procurement.Web.Api.Errors;

namespace Procurement.Web.Controllers.Api;

// InventoryAdmin: product categories. No delete: rows are never deleted, and Categories has no IsActive column.
[Route("api/categories")]
[Authorize(Roles = ApiRoles.InventoryAdmin)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public class CategoriesController : ApiControllerBase
{
    private readonly ICategoryService _categories;

    public CategoriesController(ICategoryService categories)
    {
        _categories = categories;
    }

    /// <summary>Creates a category. data = the new CategoryId.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CategoryDto.Save dto)
    {
        return this.ToCreatedResult(await _categories.CreateCategoryAsync(ActorId, dto));
    }

    /// <summary>Lists categories with their product count, sorted by name. Optional filters: search (name), isActive.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] bool? isActive)
    {
        var categories = await _categories.GetCategoriesAsync(ActorId, search, isActive);
        return this.Success($"{categories.Count} category(ies).", categories);
    }

    /// <summary>Returns one category with its product count.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(int id)
    {
        return this.Success("Category details.", await _categories.GetCategoryByIdAsync(ActorId, id));
    }

    /// <summary>Renames a category. Its products keep using it.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(int id, CategoryDto.Save dto)
    {
        return this.ToActionResult(await _categories.UpdateCategoryAsync(ActorId, id, dto));
    }

    /// <summary>Soft-deletes a category: its products keep it, but it can't be chosen for products.</summary>
    [HttpPatch("{id:int}/deactivate")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Deactivate(int id)
    {
        return this.ToActionResult(await _categories.DeactivateCategoryAsync(ActorId, id));
    }

    [HttpPatch("{id:int}/reactivate")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reactivate(int id)
    {
        return this.ToActionResult(await _categories.ReactivateCategoryAsync(ActorId, id));
    }
}
