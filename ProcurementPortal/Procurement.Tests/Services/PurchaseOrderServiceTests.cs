using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.Constants;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class PurchaseOrderServiceTests
{
    private const int AdminId = 1;
    private const int OrderId = 300;
    private readonly FakeUnitOfWork _uow = new();
    private readonly PurchaseOrderService _service;
    private readonly Supplier _acme = Build.Supplier(1, "Acme");
    private readonly Product _paper = Build.Product(1, "Paper");
    private readonly Product _toner = Build.Product(2, "Toner");
    private readonly ProductSupplier _paperOffer;
    private readonly ProductSupplier _tonerOffer;

    public PurchaseOrderServiceTests()
    {
        _uow.AddUser(Build.User(AdminId, "InventoryAdmin"));
        _uow.SupplierList.Add(_acme);
        _uow.ProductList.AddRange(new[] { _paper, _toner });
        _paperOffer = Build.Offer(100, _paper, _acme, price: 25m);
        _tonerOffer = Build.Offer(101, _toner, _acme, price: 80m);
        _uow.OfferList.AddRange(new[] { _paperOffer, _tonerOffer });

        _uow.PurchaseOrders.Setup(r => r.TryChangeStatusAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTime>())).ReturnsAsync(true);
        // The stock after a receipt: 50 for any product.
        _uow.Products.Setup(r => r.IncreaseStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>())).ReturnsAsync(50);

        _service = new PurchaseOrderService(_uow.Object, NullLogger<PurchaseOrderService>.Instance);
    }

    private static List<PurchaseOrderDto.ItemInput> Items(params (int ProductId, int Qty)[] lines) =>
        lines.Select(l => new PurchaseOrderDto.ItemInput { ProductId = l.ProductId, QuantityOrdered = l.Qty }).ToList();

    private static PurchaseOrderDto.Create NewOrder(int supplierId, params (int, int)[] lines) =>
        new() { SupplierId = supplierId, Items = Items(lines) };

    private PurchaseOrder AddOrder(string status = PurchaseOrderStatuses.Ordered)
    {
        var order = Build.Order(OrderId, _acme, status,
            Build.OrderItem(1, _paper, 10, 20m),
            Build.OrderItem(2, _toner, 2, 70m));
        _uow.OrderList.Add(order);
        return order;
    }

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_PlacesOrderWithLockedPricesAndNextNumber()
    {
        var prefix = $"PO-{DateTime.Now.Year}-";
        _uow.PurchaseOrders.Setup(r => r.GetLatestOrderNumberAsync(prefix)).ReturnsAsync(prefix + "0007");

        var result = await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 4), (2, 1)));

        Assert.True(result.Success);
        var order = Assert.Single(_uow.OrderList);
        Assert.Equal(prefix + "0008", order.OrderNumber);
        Assert.Equal(PurchaseOrderStatuses.Ordered, order.Status);
        Assert.Equal(AdminId, order.CreatedBy);
        Assert.Equal(180m, order.TotalAmount); // 4 x 25 + 1 x 80
        Assert.Equal(25m, order.Items.Single(i => i.ProductId == 1).UnitPrice);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Create_FirstOrderOfTheYear_IsNumberOne()
    {
        await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 1)));

        Assert.Equal($"PO-{DateTime.Now.Year}-0001", _uow.OrderList.Single().OrderNumber);
    }

    [Fact]
    public async Task Create_ByManager_Throws()
    {
        _uow.AddUser(Build.User(2, "Manager"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.CreatePurchaseOrderAsync(2, NewOrder(1, (1, 1))));
    }

    [Fact]
    public async Task Create_UnknownSupplier_IsValidationError()
    {
        Assert.Equal(ServiceErrors.Validation, (await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(99, (1, 1)))).Error);
    }

    [Fact]
    public async Task Create_InactiveSupplier_IsConflict()
    {
        _acme.IsActive = false;

        Assert.Equal(ServiceErrors.Conflict, (await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 1)))).Error);
    }

    [Fact]
    public async Task Create_NoItems_IsValidationError()
    {
        var result = await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1));

        Assert.Equal("An order must have at least one item.", result.Message);
    }

    [Fact]
    public async Task Create_SameProductTwice_IsValidationError()
    {
        var result = await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 1), (1, 2)));

        Assert.Contains("only once", result.Message);
    }

    [Fact]
    public async Task Create_ZeroQuantity_IsValidationError()
    {
        Assert.Equal(ServiceErrors.Validation, (await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 0)))).Error);
    }

    [Fact]
    public async Task Create_UnknownProduct_IsValidationError()
    {
        var result = await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (99, 1)));

        Assert.Equal("Product 99 was not found.", result.Message);
    }

    [Fact]
    public async Task Create_InactiveProduct_IsConflict()
    {
        _paper.IsActive = false;

        var result = await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("inactive", result.Message);
    }

    [Fact]
    public async Task Create_SupplierDoesNotOfferProduct_IsConflict()
    {
        _uow.ProductList.Add(Build.Product(3, "Chair"));

        var result = await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (3, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("doesn't supply 'Chair'", result.Message);
    }

    [Fact]
    public async Task Create_InactiveOffer_IsConflict()
    {
        _paperOffer.IsActive = false;

        Assert.Equal(ServiceErrors.Conflict, (await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 1)))).Error);
    }

    [Fact]
    public async Task Create_DatabaseRefusal_IsConflictAndNotRetried()
    {
        _uow.SaveThrows(new DbUpdateException("refused"));

        var result = await _service.CreatePurchaseOrderAsync(AdminId, NewOrder(1, (1, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.VerifySaved(Times.Once());
    }

    // ---------------------------------------------------------------- Update

    [Fact]
    public async Task Update_ChangesQuantityKeepsPriceAndCommits()
    {
        var order = AddOrder();

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 12), (2, 2)) });

        Assert.True(result.Success);
        var paper = order.Items.Single(i => i.ProductId == 1);
        Assert.Equal(12, paper.QuantityOrdered);
        Assert.Equal(20m, paper.UnitPrice);
        Assert.Equal(240m, paper.TotalPrice);
        Assert.Equal(380m, order.TotalAmount);
        _uow.PurchaseOrders.Verify(r => r.TryChangeStatusAsync(OrderId, "Ordered", "Ordered", It.IsAny<DateTime>()), Times.Once());
        _uow.VerifyCommitted(Times.Once());
    }

    [Fact]
    public async Task Update_LineLeftOut_IsRemoved()
    {
        var order = AddOrder();

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 10)) });

        Assert.True(result.Success);
        Assert.Equal(1, Assert.Single(order.Items).ProductId);
        Assert.Equal(200m, order.TotalAmount);
    }

    [Fact]
    public async Task Update_NoChange_DoesNotOpenTransaction()
    {
        AddOrder();

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 10), (2, 2)) });

        Assert.StartsWith("No changes", result.Message);
        _uow.Uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task Update_QuantityBelowAlreadyReceived_IsConflict()
    {
        AddOrder();
        _uow.TransactionList.Add(Build.StockIn(1, 6, OrderId));

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 5), (2, 2)) });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("6 unit(s)", result.Message);
    }

    [Fact]
    public async Task Update_RemovingPartlyReceivedLine_IsConflict()
    {
        AddOrder();
        _uow.TransactionList.Add(Build.StockIn(2, 1, OrderId));

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 10)) });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("can't be removed", result.Message);
    }

    [Theory]
    [InlineData(PurchaseOrderStatuses.Fulfilled)]
    [InlineData(PurchaseOrderStatuses.Cancelled)]
    public async Task Update_NotOrdered_IsConflict(string status)
    {
        AddOrder(status);

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 1)) });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    [Fact]
    public async Task Update_StatusChangedMeanwhile_IsConflictWithoutCommit()
    {
        AddOrder();
        _uow.PurchaseOrders.Setup(r => r.TryChangeStatusAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTime>())).ReturnsAsync(false);

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 11), (2, 2)) });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.VerifySaved(Times.Never());
        _uow.VerifyCommitted(Times.Never());
    }

    [Fact]
    public async Task Update_NewLineFromSupplierThatDoesNotOfferIt_IsConflict()
    {
        AddOrder();
        _uow.ProductList.Add(Build.Product(3, "Chair"));

        var result = await _service.UpdatePurchaseOrderAsync(AdminId, OrderId,
            new PurchaseOrderDto.Update { Items = Items((1, 10), (2, 2), (3, 1)) });

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    [Fact]
    public async Task Update_Missing_IsNotFound()
    {
        var result = await _service.UpdatePurchaseOrderAsync(AdminId, 404,
            new PurchaseOrderDto.Update { Items = Items((1, 1)) });

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    // ---------------------------------------------------------------- Cancel

    [Fact]
    public async Task Cancel_OrderedOrder_IsCancelled()
    {
        AddOrder();

        var result = await _service.CancelPurchaseOrderAsync(AdminId, OrderId);

        Assert.True(result.Success);
        _uow.PurchaseOrders.Verify(r => r.TryChangeStatusAsync(OrderId, "Ordered", "Cancelled", It.IsAny<DateTime>()), Times.Once());
    }

    [Fact]
    public async Task Cancel_Fulfilled_IsConflict()
    {
        AddOrder(PurchaseOrderStatuses.Fulfilled);

        Assert.Equal(ServiceErrors.Conflict, (await _service.CancelPurchaseOrderAsync(AdminId, OrderId)).Error);
    }

    [Fact]
    public async Task Cancel_ChangedMeanwhile_IsConflict()
    {
        AddOrder();
        _uow.PurchaseOrders.Setup(r => r.TryChangeStatusAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTime>())).ReturnsAsync(false);

        var result = await _service.CancelPurchaseOrderAsync(AdminId, OrderId);

        Assert.Contains("a moment ago", result.Message);
    }

    [Fact]
    public async Task Cancel_DatabaseError_IsConflict()
    {
        AddOrder();
        _uow.PurchaseOrders.Setup(r => r.TryChangeStatusAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTime>())).ThrowsAsync(new InvalidOperationException());

        var result = await _service.CancelPurchaseOrderAsync(AdminId, OrderId);

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("database error", result.Message);
    }

    [Fact]
    public async Task Cancel_Missing_IsNotFound()
    {
        Assert.Equal(ServiceErrors.NotFound, (await _service.CancelPurchaseOrderAsync(AdminId, 404)).Error);
    }

    // ---------------------------------------------------------------- Receive

    [Fact]
    public async Task Receive_AddsDueQuantitiesToStockAndCommits()
    {
        AddOrder();
        _uow.TransactionList.Add(Build.StockIn(1, 4, OrderId)); // 4 of 10 paper already received

        var result = await _service.ReceivePurchaseOrderAsync(AdminId, OrderId);

        Assert.True(result.Success);
        Assert.Contains("8 unit(s)", result.Message); // 6 paper + 2 toner
        _uow.PurchaseOrders.Verify(r => r.TryChangeStatusAsync(OrderId, "Ordered", "Fulfilled", It.IsAny<DateTime>()), Times.Once());
        _uow.ProductSuppliers.Verify(r => r.IncreaseOfferStockAsync(100, 6), Times.Once());
        _uow.ProductSuppliers.Verify(r => r.IncreaseOfferStockAsync(101, 2), Times.Once());
        _uow.Products.Verify(r => r.IncreaseStockAsync(1, 6, It.IsAny<DateTime>()), Times.Once());

        var stockIns = _uow.TransactionList.Skip(1).ToList();
        Assert.Equal(2, stockIns.Count);
        var paperIn = stockIns.Single(t => t.ProductId == 1);
        Assert.Equal("StockIn", paperIn.TransactionType);
        Assert.Equal(6, paperIn.Quantity);
        Assert.Equal(44, paperIn.PreviousQuantity); // 50 after - 6
        Assert.Equal(OrderId, paperIn.PurchaseOrderId);
        Assert.Equal(100, paperIn.ProductSupplierId);
        Assert.Equal(AdminId, paperIn.PerformedBy);
        _uow.VerifyCommitted(Times.Once());
    }

    [Fact]
    public async Task Receive_FullyReceivedLine_IsSkipped()
    {
        AddOrder();
        _uow.TransactionList.Add(Build.StockIn(2, 2, OrderId));

        await _service.ReceivePurchaseOrderAsync(AdminId, OrderId);

        _uow.ProductSuppliers.Verify(r => r.IncreaseOfferStockAsync(101, It.IsAny<int>()), Times.Never());
    }

    [Fact]
    public async Task Receive_OfferNoLongerActive_IsConflictAndNothingReceived()
    {
        AddOrder();
        _tonerOffer.IsActive = false;

        var result = await _service.ReceivePurchaseOrderAsync(AdminId, OrderId);

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("Nothing was received", result.Message);
        _uow.ProductSuppliers.Verify(r => r.IncreaseOfferStockAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never());
        _uow.VerifyCommitted(Times.Never());
    }

    [Fact]
    public async Task Receive_StatusChangedMeanwhile_IsConflict()
    {
        AddOrder();
        _uow.PurchaseOrders.Setup(r => r.TryChangeStatusAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<DateTime>())).ReturnsAsync(false);

        var result = await _service.ReceivePurchaseOrderAsync(AdminId, OrderId);

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.ProductSuppliers.Verify(r => r.IncreaseOfferStockAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never());
    }

    [Fact]
    public async Task Receive_NotOrdered_IsConflict()
    {
        AddOrder(PurchaseOrderStatuses.Cancelled);

        Assert.Equal(ServiceErrors.Conflict, (await _service.ReceivePurchaseOrderAsync(AdminId, OrderId)).Error);
    }

    [Fact]
    public async Task Receive_DatabaseError_IsConflictWithoutCommit()
    {
        AddOrder();
        _uow.Products.Setup(r => r.IncreaseStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>()))
            .ThrowsAsync(new InvalidOperationException());

        var result = await _service.ReceivePurchaseOrderAsync(AdminId, OrderId);

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.VerifyCommitted(Times.Never());
    }

    [Fact]
    public async Task Receive_Missing_IsNotFound()
    {
        Assert.Equal(ServiceErrors.NotFound, (await _service.ReceivePurchaseOrderAsync(AdminId, 404)).Error);
    }

    // ---------------------------------------------------------------- Queries

    [Fact]
    public async Task GetPurchaseOrderById_ReportsReceivedFromStockInOnly()
    {
        AddOrder();
        _uow.TransactionList.Add(Build.StockIn(1, 3, OrderId));
        _uow.TransactionList.Add(Build.StockIn(1, 2, OrderId));
        _uow.TransactionList.Add(new InventoryTransaction { ProductId = 1, TransactionType = "StockOut", Quantity = 9, PurchaseOrderId = OrderId });

        var details = await _service.GetPurchaseOrderByIdAsync(AdminId, OrderId);

        Assert.Equal(new[] { "Paper", "Toner" }, details.Items.Select(i => i.ProductName));
        Assert.Equal(5, details.Items[0].QuantityReceived);
        Assert.Equal(0, details.Items[1].QuantityReceived);
        Assert.Equal("Acme", details.SupplierName);
    }

    [Fact]
    public async Task GetPurchaseOrderById_Missing_Throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetPurchaseOrderByIdAsync(AdminId, 404));
    }

    [Fact]
    public async Task GetPurchaseOrders_FromAfterTo_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetPurchaseOrdersAsync(AdminId, from: new DateTime(2026, 2, 2), to: new DateTime(2026, 2, 1)));
    }

    [Fact]
    public async Task GetReorderSuggestions_GroupsBySupplierSortedByName()
    {
        var zeta = Build.Supplier(9, "Zeta");
        _uow.ProductSuppliers.Setup(r => r.GetLowStockOffersAsync()).ReturnsAsync(new List<ProductSupplier>
        {
            Build.Offer(200, _toner, zeta), Build.Offer(201, _toner, _acme), Build.Offer(202, _paper, _acme),
        });

        var suggestions = await _service.GetReorderSuggestionsAsync(AdminId);

        Assert.Equal(new[] { "Acme", "Zeta" }, suggestions.Select(s => s.SupplierName));
        Assert.Equal(new[] { "Paper", "Toner" }, suggestions[0].Items.Select(i => i.ProductName));
    }

    [Fact]
    public async Task GetReorderProducts_AllProducts_UsesOrderableOffersPreferredThenCheapest()
    {
        var globex = Build.Supplier(2, "Globex");
        var zeta = Build.Supplier(3, "Zeta");
        _uow.ProductSuppliers.Setup(r => r.GetOrderableOffersAsync()).ReturnsAsync(new List<ProductSupplier>
        {
            Build.Offer(200, _paper, _acme, price: 9m),
            Build.Offer(201, _paper, globex, price: 7m),
            Build.Offer(202, _paper, zeta, price: 12m, preferred: true),
        });

        var products = await _service.GetReorderProductsAsync(AdminId, onlyLow: false);

        Assert.Equal(new[] { "Zeta", "Globex", "Acme" }, Assert.Single(products).Offers.Select(o => o.SupplierName));
        _uow.ProductSuppliers.Verify(r => r.GetLowStockOffersAsync(), Times.Never());
    }
}
