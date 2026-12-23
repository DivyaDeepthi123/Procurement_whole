using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class StockServiceTests
{
    private const int AdminId = 1;
    private readonly FakeUnitOfWork _uow = new();
    private readonly StockService _service;

    public StockServiceTests()
    {
        _uow.AddUser(Build.User(AdminId, "InventoryAdmin", firstName: "Ivy", lastName: "Admin"));
        _service = new StockService(_uow.Object, NullLogger<StockService>.Instance);
    }

    [Fact]
    public async Task GetReorderList_OneRowPerProduct_FirstOfferWins_SortedByName()
    {
        var acme = Build.Supplier(1, "Acme");
        var globex = Build.Supplier(2, "Globex");
        var stapler = Build.Product(1, "Stapler", stock: 2, reorderLevel: 10);
        var binder = Build.Product(2, "Binder", stock: 0, reorderLevel: 5);
        // Repository order: preferred first, then cheapest.
        _uow.ProductSuppliers.Setup(r => r.GetLowStockOffersAsync()).ReturnsAsync(new List<ProductSupplier>
        {
            Build.Offer(10, stapler, globex, price: 4m, preferred: true),
            Build.Offer(11, stapler, acme, price: 3m),
            Build.Offer(12, binder, acme, price: 2m),
        });

        var list = await _service.GetReorderListAsync(AdminId);

        Assert.Equal(new[] { "Binder", "Stapler" }, list.Select(i => i.ProductName));
        var staplerRow = list[1];
        Assert.Equal(10, staplerRow.ProductSupplierId);
        Assert.Equal("Globex", staplerRow.SupplierName);
        Assert.True(staplerRow.IsPreferred);
        Assert.Equal(2, staplerRow.AvailableQuantity);
        Assert.Equal(10, staplerRow.ReorderLevel);
    }

    [Fact]
    public async Task GetReorderList_ByManager_Throws()
    {
        _uow.AddUser(Build.User(2, "Manager"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.GetReorderListAsync(2));
    }

    [Fact]
    public async Task GetTransactions_ComputesNewQuantity()
    {
        var actor = _uow.UserList[0];
        var product = Build.Product(1, "Stapler");
        var offer = Build.Offer(10, product, Build.Supplier(1, "Acme"));
        _uow.InventoryTransactions
            .Setup(r => r.GetFilteredAsync(It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<int?>()))
            .ReturnsAsync(new List<InventoryTransaction>
            {
                new() { TransactionId = 1, Product = product, ProductSupplier = offer, ProductSupplierId = 10,
                        TransactionType = "StockIn", Quantity = 5, PreviousQuantity = 10, PerformedByUser = actor },
                new() { TransactionId = 2, Product = product, TransactionType = "StockOut",
                        Quantity = 3, PreviousQuantity = 15, PerformedByUser = actor },
            });

        var items = await _service.GetTransactionsAsync(AdminId);

        Assert.Equal(15, items[0].NewQuantity);
        Assert.Equal("Acme", items[0].SupplierName);
        Assert.Equal(12, items[1].NewQuantity);
        Assert.Null(items[1].SupplierName);
        Assert.Equal("Ivy Admin", items[1].PerformedByName);
    }

    [Fact]
    public async Task GetTransactions_PassesWholeDayRange()
    {
        _uow.InventoryTransactions
            .Setup(r => r.GetFilteredAsync(It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<int?>()))
            .ReturnsAsync(new List<InventoryTransaction>());

        await _service.GetTransactionsAsync(AdminId, new DateTime(2026, 5, 1, 13, 0, 0), new DateTime(2026, 5, 2), productId: 7);

        _uow.InventoryTransactions.Verify(r => r.GetFilteredAsync(
            null, new DateTime(2026, 5, 1), new DateTime(2026, 5, 3).AddTicks(-1), 7), Times.Once());
    }

    [Fact]
    public async Task GetTransactions_FromAfterTo_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetTransactionsAsync(AdminId, new DateTime(2026, 5, 2), new DateTime(2026, 5, 1)));
    }

    [Fact]
    public async Task GetTransactionsPage_CleansTypeAndSearch()
    {
        _uow.InventoryTransactions
            .Setup(r => r.GetPagedAsync(It.IsAny<PageQuery>(), It.IsAny<string?>(), It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(), It.IsAny<int?>(), It.IsAny<string?>()))
            .ReturnsAsync(new PagedResult<InventoryTransaction>());
        var page = new PageQuery(2, 20);

        await _service.GetTransactionsPageAsync(AdminId, page, type: " StockIn ", search: "   ");

        _uow.InventoryTransactions.Verify(r => r.GetPagedAsync(page, "StockIn", null, null, null, null), Times.Once());
    }
}
