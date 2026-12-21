using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class CategoryService : ICategoryService
{
    private const int NameMaxLength = 100;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(IUnitOfWork uow, ILogger<CategoryService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    public async Task<ServiceResult<int>> CreateCategoryAsync(int actorId, CategoryDto.Save dto)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var name = CleanText(dto.CategoryName);
        var check = await CheckNameAsync(name, excludeCategoryId: null);
        if (check is not null)
            return ServiceResult<int>.From(check);

        var category = new Category { CategoryName = name };
        await _uow.Categories.AddAsync(category);
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult<int>.Conflict(saveError);

        _logger.LogInformation("User {ActorId} created category {CategoryId}.", actorId, category.CategoryId);
        return ServiceResult<int>.Ok(category.CategoryId, $"Category '{category.CategoryName}' was created.");
    }

    public async Task<ServiceResult> UpdateCategoryAsync(int actorId, int categoryId, CategoryDto.Save dto)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var category = await _uow.Categories.GetByIdAsync(categoryId);
        if (category is null)
            return ServiceResult.NotFound($"Category {categoryId} was not found.");

        var name = CleanText(dto.CategoryName);
        var check = await CheckNameAsync(name, excludeCategoryId: categoryId);
        if (check is not null)
            return check;

        if (category.CategoryName == name)
            return ServiceResult.Ok($"No changes were made to '{category.CategoryName}'.");

        var oldName = category.CategoryName;
        category.CategoryName = name;
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult.Conflict(saveError);

        _logger.LogInformation(
            "User {ActorId} renamed category {CategoryId} from '{OldName}' to '{NewName}'.",
            actorId,
            categoryId,
            oldName,
            name
        );
        return ServiceResult.Ok($"Category '{oldName}' was renamed to '{name}'.");
    }

    public Task<ServiceResult> DeactivateCategoryAsync(int actorId, int categoryId) =>
        SetActiveAsync(actorId, categoryId, active: false);

    public Task<ServiceResult> ReactivateCategoryAsync(int actorId, int categoryId) =>
        SetActiveAsync(actorId, categoryId, active: true);

    public async Task<List<CategoryDto.ListItem>> GetCategoriesAsync(
        int actorId,
        string? search = null,
        bool? isActive = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        IEnumerable<Category> categories = await _uow.Categories.GetAllAsync(); // sorted by name
        if (isActive.HasValue)
            categories = categories.Where(c => c.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            categories = categories.Where(c => c.CategoryName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var counts = await ProductCountsAsync();
        return categories.Select(c => ToListItem(c, counts)).ToList();
    }

    public async Task<CategoryDto.ListItem> GetCategoryByIdAsync(int actorId, int categoryId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var category =
            (await _uow.Categories.FindAsync(c => c.CategoryId == categoryId)).FirstOrDefault()
            ?? throw new KeyNotFoundException($"Category {categoryId} was not found.");

        return ToListItem(category, await ProductCountsAsync());
    }

    // Soft delete. Products already in the category keep it; it just can't be chosen for a product any more.
    private async Task<ServiceResult> SetActiveAsync(int actorId, int categoryId, bool active)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var category = await _uow.Categories.GetByIdAsync(categoryId);
        if (category is null)
            return ServiceResult.NotFound($"Category {categoryId} was not found.");

        if (category.IsActive == active)
            return ServiceResult.Ok($"'{category.CategoryName}' is already {(active ? "active" : "inactive")}.");

        category.IsActive = active;
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult.Conflict(saveError);

        _logger.LogInformation(
            "User {ActorId} {Action} category {CategoryId}.",
            actorId,
            active ? "reactivated" : "deactivated",
            categoryId
        );
        return ServiceResult.Ok(
            active
                ? $"Category '{category.CategoryName}' was reactivated."
                : $"Category '{category.CategoryName}' was deactivated. Its products keep it, but it can't be chosen for products any more."
        );
    }

    // Required, at most 100 characters, and unique (ignoring capitals and extra spaces).
    private async Task<ServiceResult?> CheckNameAsync(string name, int? excludeCategoryId)
    {
        var error = CheckRequired(name, "Category name", NameMaxLength);
        if (error is not null)
            return ServiceResult.Fail(error);

        var excludeId = excludeCategoryId ?? 0;
        var others = await _uow.Categories.FindAsync(c => c.CategoryId != excludeId);
        var nameKey = Key(name);
        if (others.Any(c => Key(c.CategoryName) == nameKey))
            return ServiceResult.Conflict($"Another category is already named '{name}'.");

        return null;
    }

    // CategoryId -> number of products, active and inactive.
    private async Task<Dictionary<int, int>> ProductCountsAsync() =>
        (await _uow.Products.GetAllAsync()).GroupBy(p => p.CategoryId).ToDictionary(g => g.Key, g => g.Count());

    private static CategoryDto.ListItem ToListItem(Category c, Dictionary<int, int> counts) =>
        new()
        {
            CategoryId = c.CategoryId,
            CategoryName = c.CategoryName,
            ProductCount = counts.GetValueOrDefault(c.CategoryId),
            IsActive = c.IsActive,
        };
}
