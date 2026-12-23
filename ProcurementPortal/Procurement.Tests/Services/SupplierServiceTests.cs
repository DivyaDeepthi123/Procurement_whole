using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.DTOs;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class SupplierServiceTests
{
    private const int AdminId = 1;
    private readonly FakeUnitOfWork _uow = new();
    private readonly SupplierService _service;

    public SupplierServiceTests()
    {
        _uow.AddUser(Build.User(AdminId, "InventoryAdmin"));
        _service = new SupplierService(_uow.Object, NullLogger<SupplierService>.Instance);
    }

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_CleansFieldsAndLowercasesEmail()
    {
        var result = await _service.CreateSupplierAsync(AdminId, new SupplierDto.Create
        {
            SupplierName = "  Acme   Corp ",
            ContactPerson = "  ",
            Email = " Sales@ACME.com ",
            Phone = " 555 0100 ",
            Address = null,
        });

        Assert.True(result.Success);
        var supplier = Assert.Single(_uow.SupplierList);
        Assert.Equal("Acme Corp", supplier.SupplierName);
        Assert.Null(supplier.ContactPerson);
        Assert.Equal("sales@acme.com", supplier.Email);
        Assert.Equal("555 0100", supplier.Phone);
        Assert.True(supplier.IsActive);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Create_ByEmployee_Throws()
    {
        _uow.AddUser(Build.User(2, "Employee"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.CreateSupplierAsync(2, new SupplierDto.Create { SupplierName = "Acme" }));
    }

    [Fact]
    public async Task Create_InvalidEmail_IsValidationError()
    {
        var result = await _service.CreateSupplierAsync(AdminId,
            new SupplierDto.Create { SupplierName = "Acme", Email = "not-an-email" });

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Empty(_uow.SupplierList);
    }

    [Fact]
    public async Task Create_MissingName_IsValidationError()
    {
        var result = await _service.CreateSupplierAsync(AdminId, new SupplierDto.Create { SupplierName = " " });

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Equal("Supplier name is required.", result.Message);
    }

    [Fact]
    public async Task Create_PhoneTooLong_IsValidationError()
    {
        var result = await _service.CreateSupplierAsync(AdminId,
            new SupplierDto.Create { SupplierName = "Acme", Phone = new string('1', 21) });

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Contains("Phone", result.Message);
    }

    [Fact]
    public async Task Create_DuplicateName_IsConflict()
    {
        _uow.SupplierList.Add(Build.Supplier(5, "Acme Corp"));

        var result = await _service.CreateSupplierAsync(AdminId, new SupplierDto.Create { SupplierName = "ACME  corp" });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    // ---------------------------------------------------------------- Update

    [Fact]
    public async Task Update_ChangesOnlyDifferentFields()
    {
        var supplier = Build.Supplier(5, "Acme");
        supplier.Phone = "111";
        _uow.SupplierList.Add(supplier);

        var result = await _service.UpdateSupplierAsync(AdminId, 5,
            new SupplierDto.Update { SupplierName = "Acme", Phone = "222", Email = "A@B.COM" });

        Assert.True(result.Success);
        Assert.Equal("222", supplier.Phone);
        Assert.Equal("a@b.com", supplier.Email);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Update_NothingChanged_DoesNotSave()
    {
        var supplier = Build.Supplier(5, "Acme");
        supplier.Email = "a@b.com";
        _uow.SupplierList.Add(supplier);

        var result = await _service.UpdateSupplierAsync(AdminId, 5,
            new SupplierDto.Update { SupplierName = " Acme ", Email = "A@b.com" });

        Assert.True(result.Success);
        Assert.StartsWith("No changes", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Update_KeepingOwnName_IsNotADuplicate()
    {
        _uow.SupplierList.Add(Build.Supplier(5, "Acme"));

        var result = await _service.UpdateSupplierAsync(AdminId, 5,
            new SupplierDto.Update { SupplierName = "ACME" });

        Assert.True(result.Success);
    }

    [Fact]
    public async Task Update_NameOfAnotherSupplier_IsConflict()
    {
        _uow.SupplierList.Add(Build.Supplier(5, "Acme"));
        _uow.SupplierList.Add(Build.Supplier(6, "Globex"));

        var result = await _service.UpdateSupplierAsync(AdminId, 5, new SupplierDto.Update { SupplierName = "globex" });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    [Fact]
    public async Task Update_Missing_IsNotFound()
    {
        var result = await _service.UpdateSupplierAsync(AdminId, 404, new SupplierDto.Update { SupplierName = "X" });

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    // ---------------------------------------------------------------- Deactivate / reactivate

    [Fact]
    public async Task Deactivate_SetsInactive()
    {
        var supplier = Build.Supplier(5);
        _uow.SupplierList.Add(supplier);

        var result = await _service.DeactivateSupplierAsync(AdminId, 5);

        Assert.True(result.Success);
        Assert.False(supplier.IsActive);
    }

    [Fact]
    public async Task Reactivate_AlreadyActive_DoesNotSave()
    {
        _uow.SupplierList.Add(Build.Supplier(5));

        var result = await _service.ReactivateSupplierAsync(AdminId, 5);

        Assert.True(result.Success);
        Assert.Contains("already active", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Deactivate_Missing_IsNotFound()
    {
        Assert.Equal(ServiceErrors.NotFound, (await _service.DeactivateSupplierAsync(AdminId, 404)).Error);
    }

    // ---------------------------------------------------------------- Queries

    [Fact]
    public async Task GetSuppliers_SearchesNameContactAndEmail()
    {
        var byContact = Build.Supplier(1, "Acme");
        byContact.ContactPerson = "Priya Shah";
        var byEmail = Build.Supplier(2, "Globex");
        byEmail.Email = "priya@globex.com";
        var inactive = Build.Supplier(3, "Priya Traders", active: false);
        _uow.SupplierList.AddRange(new[] { byContact, byEmail, inactive, Build.Supplier(4, "Initech") });

        var found = await _service.GetSuppliersAsync(AdminId, search: "PRIYA");
        var activeOnly = await _service.GetSuppliersAsync(AdminId, search: "priya", isActive: true);

        Assert.Equal(new[] { 1, 2, 3 }, found.Select(s => s.SupplierId));
        Assert.Equal(new[] { 1, 2 }, activeOnly.Select(s => s.SupplierId));
    }

    [Fact]
    public async Task GetSuppliersPage_PassesCleanedSearch()
    {
        _uow.Suppliers.Setup(r => r.GetPagedAsync(It.IsAny<PageQuery>(), It.IsAny<string?>(), It.IsAny<bool?>()))
            .ReturnsAsync(new PagedResult<Procurement.Models.Entities.Supplier>
            {
                Items = new() { Build.Supplier(1, "Acme") }, TotalCount = 1,
            });

        var page = await _service.GetSuppliersPageAsync(AdminId, new PageQuery(), search: "  ", isActive: true);

        Assert.Equal("Acme", Assert.Single(page.Items).SupplierName);
        _uow.Suppliers.Verify(r => r.GetPagedAsync(It.IsAny<PageQuery>(), null, true), Times.Once());
    }

    [Fact]
    public async Task GetSupplierById_Missing_Throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetSupplierByIdAsync(AdminId, 404));
    }

    [Fact]
    public async Task GetSupplierById_ListsActiveOffersFirstThenByName()
    {
        var supplier = Build.Supplier(5, "Acme");
        supplier.Address = "1 Main St";
        supplier.ProductSuppliers.Add(Build.Offer(1, Build.Product(1, "Zebra Pen"), supplier));
        supplier.ProductSuppliers.Add(Build.Offer(2, Build.Product(2, "Apple Pen"), supplier, active: false));
        supplier.ProductSuppliers.Add(Build.Offer(3, Build.Product(3, "Blue Pen"), supplier, stock: 4));
        _uow.Suppliers.Setup(r => r.GetWithProductsAsync(5)).ReturnsAsync(supplier);

        var details = await _service.GetSupplierByIdAsync(AdminId, 5);

        Assert.Equal("1 Main St", details.Address);
        Assert.Equal(new[] { "Blue Pen", "Zebra Pen", "Apple Pen" }, details.Products.Select(p => p.ProductName));
        Assert.Equal(4, details.Products[0].QuantityInStock);
    }
}
