using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class CategoryServiceTests
{
    private const int AdminId = 1;
    private readonly FakeUnitOfWork _uow = new();
    private readonly CategoryService _service;

    public CategoryServiceTests()
    {
        _uow.AddUser(Build.User(AdminId, "InventoryAdmin"));
        _service = new CategoryService(_uow.Object, NullLogger<CategoryService>.Instance);
    }

    private static CategoryDto.Save Save(string name) => new() { CategoryName = name };

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_CleansNameAndSaves()
    {
        var result = await _service.CreateCategoryAsync(AdminId, Save("  Office   Supplies "));

        Assert.True(result.Success);
        var added = Assert.Single(_uow.CategoryList);
        Assert.Equal("Office Supplies", added.CategoryName);
        Assert.True(added.IsActive);
        _uow.VerifySaved(Times.Once());
    }

    [Theory]
    [InlineData("Employee")]
    [InlineData("Manager")]
    [InlineData("SystemAdmin")]
    public async Task Create_ByOtherRole_Throws(string role)
    {
        _uow.AddUser(Build.User(2, role));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.CreateCategoryAsync(2, Save("Tools")));
        Assert.Empty(_uow.CategoryList);
    }

    [Fact]
    public async Task Create_ByInactiveAdmin_Throws()
    {
        _uow.AddUser(Build.User(2, "InventoryAdmin", active: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.CreateCategoryAsync(2, Save("Tools")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    public async Task Create_EmptyName_IsValidationError(string name)
    {
        var result = await _service.CreateCategoryAsync(AdminId, Save(name));

        Assert.False(result.Success);
        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Equal("Category name is required.", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Create_NameTooLong_IsValidationError()
    {
        var result = await _service.CreateCategoryAsync(AdminId, Save(new string('a', 101)));

        Assert.Equal(ServiceErrors.Validation, result.Error);
    }

    [Fact]
    public async Task Create_NameAtMaxLength_IsAllowed()
    {
        var result = await _service.CreateCategoryAsync(AdminId, Save(new string('a', 100)));

        Assert.True(result.Success);
    }

    [Fact]
    public async Task Create_DuplicateNameIgnoringCaseAndSpaces_IsConflict()
    {
        _uow.CategoryList.Add(Build.Category(5, "Office Supplies"));

        var result = await _service.CreateCategoryAsync(AdminId, Save("office    SUPPLIES"));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Single(_uow.CategoryList);
    }

    [Fact]
    public async Task Create_DatabaseRefusesSave_IsConflict()
    {
        _uow.SaveThrows(new DbUpdateException("refused"));

        var result = await _service.CreateCategoryAsync(AdminId, Save("Tools"));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("database error", result.Message);
    }

    // ---------------------------------------------------------------- Update

    [Fact]
    public async Task Update_Renames()
    {
        var category = Build.Category(5, "Tools");
        _uow.CategoryList.Add(category);

        var result = await _service.UpdateCategoryAsync(AdminId, 5, Save(" Hand  Tools "));

        Assert.True(result.Success);
        Assert.Equal("Hand Tools", category.CategoryName);
        Assert.Equal("Category 'Tools' was renamed to 'Hand Tools'.", result.Message);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Update_ChangingOnlyCaseOfOwnName_IsAllowed()
    {
        var category = Build.Category(5, "tools");
        _uow.CategoryList.Add(category);

        var result = await _service.UpdateCategoryAsync(AdminId, 5, Save("Tools"));

        Assert.True(result.Success);
        Assert.Equal("Tools", category.CategoryName);
    }

    [Fact]
    public async Task Update_SameName_DoesNotSave()
    {
        _uow.CategoryList.Add(Build.Category(5, "Tools"));

        var result = await _service.UpdateCategoryAsync(AdminId, 5, Save("Tools"));

        Assert.True(result.Success);
        Assert.StartsWith("No changes", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Update_NameOfAnotherCategory_IsConflict()
    {
        _uow.CategoryList.Add(Build.Category(5, "Tools"));
        _uow.CategoryList.Add(Build.Category(6, "Paper"));

        var result = await _service.UpdateCategoryAsync(AdminId, 5, Save("PAPER"));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    [Fact]
    public async Task Update_Missing_IsNotFound()
    {
        var result = await _service.UpdateCategoryAsync(AdminId, 404, Save("Tools"));

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    // ---------------------------------------------------------------- Deactivate / reactivate

    [Fact]
    public async Task Deactivate_ActiveCategory_SetsInactive()
    {
        var category = Build.Category(5, "Tools");
        _uow.CategoryList.Add(category);

        var result = await _service.DeactivateCategoryAsync(AdminId, 5);

        Assert.True(result.Success);
        Assert.False(category.IsActive);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Deactivate_AlreadyInactive_DoesNotSave()
    {
        _uow.CategoryList.Add(Build.Category(5, "Tools", active: false));

        var result = await _service.DeactivateCategoryAsync(AdminId, 5);

        Assert.True(result.Success);
        Assert.Equal("'Tools' is already inactive.", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Reactivate_InactiveCategory_SetsActive()
    {
        var category = Build.Category(5, "Tools", active: false);
        _uow.CategoryList.Add(category);

        var result = await _service.ReactivateCategoryAsync(AdminId, 5);

        Assert.True(result.Success);
        Assert.True(category.IsActive);
    }

    [Fact]
    public async Task Deactivate_Missing_IsNotFound()
    {
        var result = await _service.DeactivateCategoryAsync(AdminId, 404);

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    // ---------------------------------------------------------------- Queries

    [Fact]
    public async Task GetCategories_FiltersAndCountsProducts()
    {
        _uow.CategoryList.AddRange(new[]
        {
            Build.Category(1, "Office Supplies"),
            Build.Category(2, "Office Furniture", active: false),
            Build.Category(3, "Tools"),
        });
        _uow.ProductList.AddRange(new[]
        {
            Build.Product(10, categoryId: 1), Build.Product(11, categoryId: 1), Build.Product(12, categoryId: 3),
        });

        var all = await _service.GetCategoriesAsync(AdminId);
        var activeOffice = await _service.GetCategoriesAsync(AdminId, search: " office ", isActive: true);

        Assert.Equal(3, all.Count);
        Assert.Equal(2, all.Single(c => c.CategoryId == 1).ProductCount);
        Assert.Equal(0, all.Single(c => c.CategoryId == 2).ProductCount);
        var only = Assert.Single(activeOffice);
        Assert.Equal("Office Supplies", only.CategoryName);
    }

    [Fact]
    public async Task GetCategoryById_Missing_Throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetCategoryByIdAsync(AdminId, 404));
    }

    [Fact]
    public async Task GetCategoryById_ReturnsCategoryWithCount()
    {
        _uow.CategoryList.Add(Build.Category(1, "Tools"));
        _uow.ProductList.Add(Build.Product(10, categoryId: 1));

        var item = await _service.GetCategoryByIdAsync(AdminId, 1);

        Assert.Equal("Tools", item.CategoryName);
        Assert.Equal(1, item.ProductCount);
    }
}
