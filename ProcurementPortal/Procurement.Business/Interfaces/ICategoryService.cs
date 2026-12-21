using Procurement.Models.DTOs;

namespace Procurement.Business.Interfaces;

// InventoryAdmin only. actorId comes from the logged-in user's claims.
// Actions return a ServiceResult; queries return data and throw KeyNotFoundException when not found.
// Not logged in / not allowed throws UnauthorizedAccessException.
// No delete: rows are never deleted, and Categories has no IsActive column to deactivate.
public interface ICategoryService
{
    // Data = the new CategoryId.
    Task<ServiceResult<int>> CreateCategoryAsync(int actorId, CategoryDto.Save dto);

    Task<ServiceResult> UpdateCategoryAsync(int actorId, int categoryId, CategoryDto.Save dto);

    // Sorted by name. search matches the name.
    Task<List<CategoryDto.ListItem>> GetCategoriesAsync(int actorId, string? search = null, bool? isActive = null);

    Task<CategoryDto.ListItem> GetCategoryByIdAsync(int actorId, int categoryId);

    // Soft delete. Products keep an inactive category, but it can't be chosen for a product.
    Task<ServiceResult> DeactivateCategoryAsync(int actorId, int categoryId);
    Task<ServiceResult> ReactivateCategoryAsync(int actorId, int categoryId);
}
