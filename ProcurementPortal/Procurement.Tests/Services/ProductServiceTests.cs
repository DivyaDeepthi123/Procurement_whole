using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class ProductServiceTests
{
    private const int AdminId = 1;
    private readonly FakeUnitOfWork _uow = new();
    private readonly ProductService _service;
    private readonly Supplier _acme = Build.Supplier(1, "Acme");
    private readonly Supplier _globex = Build.Supplier(2, "Globex");

    public ProductServiceTests()
    {
        _uow.AddUser(Build.User(AdminId, "InventoryAdmin"));
        _uow.CategoryList.Add(Build.Category(1, "Office"));
        _uow.CategoryList.Add(Build.Category(2, "Old Stuff", active: false));
        _uow.CategoryList.Add(Build.Category(3, "Tools"));
        _uow.SupplierList.AddRange(new[] { _acme, _globex, Build.Supplier(3, "Closed Ltd", active: false) });
        _service = new ProductService(_uow.Object, NullLogger<ProductService>.Instance);
    }

    private static ProductDto.Create NewProduct(params ProductDto.SupplierOffer[] offers) => new()
    {
        ProductName = "Stapler",
        SKU = "STP-1",
        CategoryId = 1,
        ReorderLevel = 5,
        Suppliers = offers.ToList(),
    };

    private static ProductDto.SupplierOffer Offer(int supplierId, decimal price = 10m, bool preferred = false) =>
        new() { SupplierId = supplierId, SupplierPrice = price, IsPreferred = preferred };

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_AddsProductWithOffersAndZeroStock()
    {
        var result = await _service.CreateProductAsync(AdminId, NewProduct(Offer(1, 4.5m, preferred: true), Offer(2, 5m)));

        Assert.True(result.Success);
        var product = Assert.Single(_uow.ProductList);
        Assert.Equal("Stapler", product.ProductName);
        Assert.Equal(0, product.AvailableQuantity);
        Assert.Equal(5, product.ReorderLevel);
        Assert.Equal(2, product.ProductSuppliers.Count);
        Assert.All(product.ProductSuppliers, ps => Assert.Equal(0, ps.QuantityInStock));
        Assert.True(product.ProductSuppliers.Single(ps => ps.SupplierId == 1).IsPreferred);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Create_WithoutOffers_IsAllowed()
    {
        var dto = NewProduct();
        dto.Suppliers = null!;

        var result = await _service.CreateProductAsync(AdminId, dto);

        Assert.True(result.Success);
    }

    [Fact]
    public async Task Create_ByEmployee_Throws()
    {
        _uow.AddUser(Build.User(2, "Employee"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.CreateProductAsync(2, NewProduct()));
    }

    [Theory]
    [InlineData("", "SKU-1", "Product name is required.")]
    [InlineData("Stapler", "  ", "Product code is required.")]
    public async Task Create_MissingNameOrSku_IsValidationError(string name, string sku, string message)
    {
        var dto = NewProduct();
        dto.ProductName = name;
        dto.SKU = sku;

        var result = await _service.CreateProductAsync(AdminId, dto);

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Equal(message, result.Message);
    }

    [Fact]
    public async Task Create_UnknownCategory_IsValidationError()
    {
        var dto = NewProduct();
        dto.CategoryId = 99;

        var result = await _service.CreateProductAsync(AdminId, dto);

        Assert.Equal(ServiceErrors.Validation, result.Error);
    }

    [Fact]
    public async Task Create_InactiveCategory_IsValidationError()
    {
        var dto = NewProduct();
        dto.CategoryId = 2;

        var result = await _service.CreateProductAsync(AdminId, dto);

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Contains("inactive", result.Message);
    }

    [Fact]
    public async Task Create_DuplicateName_IsConflict()
    {
        _uow.ProductList.Add(Build.Product(9, "STAPLER", "OTHER"));

        var result = await _service.CreateProductAsync(AdminId, NewProduct());

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("named", result.Message);
    }

    [Fact]
    public async Task Create_DuplicateSkuIgnoringCase_IsConflict()
    {
        _uow.ProductList.Add(Build.Product(9, "Something else", "stp-1"));

        var result = await _service.CreateProductAsync(AdminId, NewProduct());

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("Product code", result.Message);
    }

    [Fact]
    public async Task Create_NegativeReorderLevel_IsValidationError()
    {
        var dto = NewProduct();
        dto.ReorderLevel = -1;

        Assert.Equal(ServiceErrors.Validation, (await _service.CreateProductAsync(AdminId, dto)).Error);
    }

    [Fact]
    public async Task Create_SameSupplierTwice_IsValidationError()
    {
        var result = await _service.CreateProductAsync(AdminId, NewProduct(Offer(1), Offer(1, 12m)));

        Assert.Equal("Each supplier can be added only once to a product.", result.Message);
    }

    [Fact]
    public async Task Create_TwoPreferredSuppliers_IsValidationError()
    {
        var result = await _service.CreateProductAsync(AdminId,
            NewProduct(Offer(1, preferred: true), Offer(2, preferred: true)));

        Assert.Equal("Only one supplier can be the preferred supplier.", result.Message);
    }

    [Theory]
    [InlineData(1, 0, "Supplier price must be greater than 0.")]
    [InlineData(99, 5, "Supplier 99 was not found.")]
    [InlineData(3, 5, "Supplier 'Closed Ltd' is inactive.")]
    public async Task Create_BadOffer_IsValidationError(int supplierId, int price, string message)
    {
        var result = await _service.CreateProductAsync(AdminId, NewProduct(Offer(supplierId, price)));

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Equal(message, result.Message);
        Assert.Empty(_uow.ProductList);
    }

    [Fact]
    public async Task Create_SaveRefused_IsConflict()
    {
        _uow.SaveThrows(new DbUpdateException("refused"));

        var result = await _service.CreateProductAsync(AdminId, NewProduct());

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    // ---------------------------------------------------------------- Update

    private Product AddProduct(int categoryId = 1)
    {
        var product = Build.Product(10, "Stapler", "STP-1", categoryId: categoryId, reorderLevel: 5);
        _uow.ProductList.Add(product);
        return product;
    }

    [Fact]
    public async Task Update_ChangesFieldsAndSetsUpdatedAt()
    {
        var product = AddProduct();

        var result = await _service.UpdateProductAsync(AdminId, 10,
            new ProductDto.Update { ProductName = "Heavy  Stapler", SKU = "STP-2", CategoryId = 3, ReorderLevel = 8 });

        Assert.True(result.Success);
        Assert.Equal("Heavy Stapler", product.ProductName);
        Assert.Equal("STP-2", product.SKU);
        Assert.Equal(3, product.CategoryId);
        Assert.Equal(8, product.ReorderLevel);
        Assert.NotNull(product.UpdatedAt);
    }

    [Fact]
    public async Task Update_NullReorderLevel_LeavesItUnchanged()
    {
        var product = AddProduct();

        var result = await _service.UpdateProductAsync(AdminId, 10,
            new ProductDto.Update { ProductName = "Stapler", SKU = "STP-1", CategoryId = 1, ReorderLevel = null });

        Assert.True(result.Success);
        Assert.Equal(5, product.ReorderLevel);
        Assert.StartsWith("No changes", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Update_KeepingInactiveCategory_IsAllowed()
    {
        AddProduct(categoryId: 2);

        var result = await _service.UpdateProductAsync(AdminId, 10,
            new ProductDto.Update { ProductName = "Renamed", SKU = "STP-1", CategoryId = 2 });

        Assert.True(result.Success);
    }

    [Fact]
    public async Task Update_MovingToInactiveCategory_IsValidationError()
    {
        AddProduct(categoryId: 1);

        var result = await _service.UpdateProductAsync(AdminId, 10,
            new ProductDto.Update { ProductName = "Stapler", SKU = "STP-1", CategoryId = 2 });

        Assert.Equal(ServiceErrors.Validation, result.Error);
    }

    [Fact]
    public async Task Update_SkuOfAnotherProduct_IsConflict()
    {
        AddProduct();
        _uow.ProductList.Add(Build.Product(11, "Pen", "PEN-1"));

        var result = await _service.UpdateProductAsync(AdminId, 10,
            new ProductDto.Update { ProductName = "Stapler", SKU = "pen-1", CategoryId = 1 });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    [Fact]
    public async Task Update_NegativeReorderLevel_IsValidationError()
    {
        AddProduct();

        var result = await _service.UpdateProductAsync(AdminId, 10,
            new ProductDto.Update { ProductName = "Stapler", SKU = "STP-1", CategoryId = 1, ReorderLevel = -3 });

        Assert.Equal(ServiceErrors.Validation, result.Error);
    }

    [Fact]
    public async Task Update_Missing_IsNotFound()
    {
        var result = await _service.UpdateProductAsync(AdminId, 404,
            new ProductDto.Update { ProductName = "X", SKU = "X", CategoryId = 1 });

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    // ---------------------------------------------------------------- Deactivate / reactivate

    [Fact]
    public async Task Deactivate_SetsInactiveAndUpdatedAt()
    {
        var product = AddProduct();

        var result = await _service.DeactivateProductAsync(AdminId, 10);

        Assert.True(result.Success);
        Assert.False(product.IsActive);
        Assert.NotNull(product.UpdatedAt);
    }

    [Fact]
    public async Task Reactivate_AlreadyActive_DoesNotSave()
    {
        AddProduct();

        var result = await _service.ReactivateProductAsync(AdminId, 10);

        Assert.Contains("already active", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    // ---------------------------------------------------------------- Add supplier to product

    [Fact]
    public async Task AddSupplier_NewOffer_IsAddedAndCommitted()
    {
        AddProduct();

        var result = await _service.AddSupplierToProductAsync(AdminId, 10, Offer(1, 7m));

        Assert.True(result.Success);
        var offer = Assert.Single(_uow.OfferList);
        Assert.Equal(7m, offer.SupplierPrice);
        Assert.True(offer.IsActive);
        _uow.VerifyCommitted(Times.Once());
    }

    [Fact]
    public async Task AddSupplier_ProductMissing_IsNotFound()
    {
        var result = await _service.AddSupplierToProductAsync(AdminId, 404, Offer(1));

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    [Fact]
    public async Task AddSupplier_ActiveOfferExists_IsConflict()
    {
        var product = AddProduct();
        _uow.OfferList.Add(Build.Offer(50, product, _acme));

        var result = await _service.AddSupplierToProductAsync(AdminId, 10, Offer(1));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.Uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task AddSupplier_InactiveOfferExists_IsReactivatedKeepingStock()
    {
        var product = AddProduct();
        var old = Build.Offer(50, product, _acme, price: 3m, stock: 6, active: false);
        _uow.OfferList.Add(old);

        var result = await _service.AddSupplierToProductAsync(AdminId, 10, Offer(1, 9m));

        Assert.True(result.Success);
        Assert.Equal(50, result.Data);
        Assert.True(old.IsActive);
        Assert.Equal(9m, old.SupplierPrice);
        Assert.Equal(6, old.QuantityInStock);
        Assert.Single(_uow.OfferList);
    }

    [Fact]
    public async Task AddSupplier_AsPreferred_ClearsOtherPreferredOffer()
    {
        var product = AddProduct();
        var current = Build.Offer(50, product, _globex, preferred: true);
        _uow.OfferList.Add(current);

        var result = await _service.AddSupplierToProductAsync(AdminId, 10, Offer(1, 5m, preferred: true));

        Assert.True(result.Success);
        Assert.False(current.IsPreferred);
        Assert.True(_uow.OfferList.Single(o => o.SupplierId == 1).IsPreferred);
        _uow.VerifySaved(Times.Exactly(2));
        _uow.VerifyCommitted(Times.Once());
    }

    [Fact]
    public async Task AddSupplier_InactiveSupplier_IsValidationError()
    {
        AddProduct();

        var result = await _service.AddSupplierToProductAsync(AdminId, 10, Offer(3));

        Assert.Equal(ServiceErrors.Validation, result.Error);
    }

    [Fact]
    public async Task AddSupplier_SaveRefused_DoesNotCommit()
    {
        AddProduct();
        _uow.SaveThrows(new DbUpdateException("refused"));

        var result = await _service.AddSupplierToProductAsync(AdminId, 10, Offer(1));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.VerifyCommitted(Times.Never());
    }

    // ---------------------------------------------------------------- Offer price

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task UpdateOfferPrice_NotPositive_IsValidationError(int price)
    {
        var result = await _service.UpdateOfferPriceAsync(AdminId, 50, new ProductDto.OfferPrice { SupplierPrice = price });

        Assert.Equal(ServiceErrors.Validation, result.Error);
    }

    [Fact]
    public async Task UpdateOfferPrice_Missing_IsNotFound()
    {
        var result = await _service.UpdateOfferPriceAsync(AdminId, 404, new ProductDto.OfferPrice { SupplierPrice = 5 });

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    [Fact]
    public async Task UpdateOfferPrice_SamePrice_DoesNotSave()
    {
        _uow.OfferList.Add(Build.Offer(50, AddProduct(), _acme, price: 5m));

        var result = await _service.UpdateOfferPriceAsync(AdminId, 50, new ProductDto.OfferPrice { SupplierPrice = 5m });

        Assert.Equal("No changes were made.", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task UpdateOfferPrice_ChangesPrice()
    {
        var offer = Build.Offer(50, AddProduct(), _acme, price: 5m);
        _uow.OfferList.Add(offer);

        var result = await _service.UpdateOfferPriceAsync(AdminId, 50, new ProductDto.OfferPrice { SupplierPrice = 6.25m });

        Assert.True(result.Success);
        Assert.Equal(6.25m, offer.SupplierPrice);
    }

    // ---------------------------------------------------------------- Deactivate offer

    [Fact]
    public async Task DeactivateOffer_ClearsPreferredAndMentionsStock()
    {
        var offer = Build.Offer(50, AddProduct(), _acme, stock: 4, preferred: true);
        _uow.OfferList.Add(offer);

        var result = await _service.DeactivateProductSupplierAsync(AdminId, 50);

        Assert.True(result.Success);
        Assert.False(offer.IsActive);
        Assert.False(offer.IsPreferred);
        Assert.Contains("4 unit(s)", result.Message);
    }

    [Fact]
    public async Task DeactivateOffer_AlreadyInactive_DoesNotSave()
    {
        _uow.OfferList.Add(Build.Offer(50, AddProduct(), _acme, active: false));

        var result = await _service.DeactivateProductSupplierAsync(AdminId, 50);

        Assert.Contains("already inactive", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    // ---------------------------------------------------------------- Preferred supplier

    [Fact]
    public async Task SetPreferred_ClearsOldPreferredAndCommits()
    {
        var product = AddProduct();
        var old = Build.Offer(50, product, _globex, preferred: true);
        var chosen = Build.Offer(51, product, _acme);
        _uow.OfferList.AddRange(new[] { old, chosen });

        var result = await _service.SetPreferredSupplierAsync(AdminId, 51);

        Assert.True(result.Success);
        Assert.True(chosen.IsPreferred);
        Assert.False(old.IsPreferred);
        _uow.VerifySaved(Times.Exactly(2));
        _uow.VerifyCommitted(Times.Once());
    }

    [Fact]
    public async Task SetPreferred_NoOtherPreferred_SavesOnce()
    {
        _uow.OfferList.Add(Build.Offer(51, AddProduct(), _acme));

        var result = await _service.SetPreferredSupplierAsync(AdminId, 51);

        Assert.True(result.Success);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task SetPreferred_AlreadyPreferred_DoesNothing()
    {
        _uow.OfferList.Add(Build.Offer(51, AddProduct(), _acme, preferred: true));

        var result = await _service.SetPreferredSupplierAsync(AdminId, 51);

        Assert.True(result.Success);
        Assert.Contains("already the preferred", result.Message);
        _uow.Uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task SetPreferred_InactiveOffer_IsConflict()
    {
        _uow.OfferList.Add(Build.Offer(51, AddProduct(), _acme, active: false));

        Assert.Equal(ServiceErrors.Conflict, (await _service.SetPreferredSupplierAsync(AdminId, 51)).Error);
    }

    [Fact]
    public async Task SetPreferred_InactiveSupplier_IsConflict()
    {
        _uow.OfferList.Add(Build.Offer(51, AddProduct(), Build.Supplier(3, "Closed Ltd", active: false)));

        var result = await _service.SetPreferredSupplierAsync(AdminId, 51);

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("Supplier", result.Message);
    }

    [Fact]
    public async Task SetPreferred_UnexpectedError_IsConflictWithoutCommit()
    {
        _uow.OfferList.Add(Build.Offer(51, AddProduct(), _acme));
        _uow.SaveThrows(new InvalidOperationException("connection lost"));

        var result = await _service.SetPreferredSupplierAsync(AdminId, 51);

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("database error", result.Message);
        _uow.VerifyCommitted(Times.Never());
    }

    // ---------------------------------------------------------------- Catalog and queries

    [Theory]
    [InlineData("Employee")]
    [InlineData("Manager")]
    [InlineData("SystemAdmin")]
    public async Task GetEmployeeCatalog_AnyActiveUser_SeesInStockFlagOnly(string role)
    {
        _uow.AddUser(Build.User(2, role));
        var product = Build.Product(10, "Stapler");
        _uow.ProductSuppliers.Setup(r => r.GetActiveWithDetailsAsync()).ReturnsAsync(new List<ProductSupplier>
        {
            Build.Offer(50, product, _acme, stock: 3),
            Build.Offer(51, product, _globex, stock: 0),
        });

        var catalog = await _service.GetEmployeeCatalogAsync(2);

        Assert.True(catalog[0].InStock);
        Assert.False(catalog[1].InStock);
        Assert.Equal("General", catalog[0].CategoryName);
    }

    [Fact]
    public async Task GetEmployeeCatalog_InactiveUser_Throws()
    {
        _uow.AddUser(Build.User(2, "Employee", active: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.GetEmployeeCatalogAsync(2));
    }

    [Fact]
    public async Task GetProductById_SortsOffersActiveThenPreferredThenCheapest()
    {
        var product = Build.Product(10, "Stapler");
        product.ProductSuppliers.Add(Build.Offer(1, product, _acme, price: 3m, active: false));
        product.ProductSuppliers.Add(Build.Offer(2, product, _acme, price: 9m));
        product.ProductSuppliers.Add(Build.Offer(3, product, _globex, price: 8m, preferred: true));
        product.ProductSuppliers.Add(Build.Offer(4, product, _globex, price: 5m));
        _uow.Products.Setup(r => r.GetWithDetailsAsync(10)).ReturnsAsync(product);

        var details = await _service.GetProductByIdAsync(AdminId, 10);

        Assert.Equal(new[] { 3, 4, 2, 1 }, details.Suppliers.Select(s => s.ProductSupplierId));
    }

    [Fact]
    public async Task GetProductById_Missing_Throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetProductByIdAsync(AdminId, 404));
    }

    [Fact]
    public async Task GetProducts_FiltersByActive()
    {
        _uow.Products.Setup(r => r.GetAllWithCategoryAsync(It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<bool>()))
            .ReturnsAsync(new List<Product> { Build.Product(1), Build.Product(2, "Pen", active: false) });

        var active = await _service.GetProductsAsync(AdminId, isActive: true);

        Assert.Equal(1, Assert.Single(active).ProductId);
    }
}
