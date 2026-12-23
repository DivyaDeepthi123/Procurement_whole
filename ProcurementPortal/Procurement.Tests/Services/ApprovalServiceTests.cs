using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class ApprovalServiceTests
{
    private const int ManagerId = 5;
    private const int EmployeeId = 10;
    private const int RequestId = 200;
    private readonly FakeUnitOfWork _uow = new();
    private readonly ApprovalService _service;
    private readonly ProductSupplier _offer;
    private readonly PurchaseRequest _request;

    public ApprovalServiceTests()
    {
        _uow.AddUser(Build.User(ManagerId, "Manager", managerId: 1));
        var employee = _uow.AddUser(Build.User(EmployeeId, "Employee", managerId: ManagerId, firstName: "Ravi", lastName: "Kumar"));
        _offer = Build.Offer(100, Build.Product(1, "Laptop"), Build.Supplier(1, "Acme"), price: 50m, stock: 10);
        _request = Build.Request(RequestId, employee, "Pending", Build.RequestItem(1, _offer, 3));
        _uow.RequestList.Add(_request);

        // By default the decision and the stock moves succeed.
        _uow.PurchaseRequests.Setup(r => r.TryDecideAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(),
            It.IsAny<string?>(), It.IsAny<DateTime>())).ReturnsAsync(true);
        _uow.ProductSuppliers.Setup(r => r.TryReduceOfferStockAsync(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync(7);
        _uow.Products.Setup(r => r.TryReduceStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>())).ReturnsAsync(17);

        _service = new ApprovalService(_uow.Object, NullLogger<ApprovalService>.Instance);
    }

    private static ApprovalDto.Decision Comments(string? text) => new() { Comments = text };

    // ---------------------------------------------------------------- Approve

    [Fact]
    public async Task Approve_DecidesIssuesStockAndCommits()
    {
        var result = await _service.ApproveAsync(ManagerId, RequestId, Comments(" ok "));

        Assert.True(result.Success);
        Assert.Contains("approved", result.Message);
        _uow.PurchaseRequests.Verify(r => r.TryDecideAsync(RequestId, "Approved", ManagerId, "ok", It.IsAny<DateTime>()), Times.Once());
        _uow.ProductSuppliers.Verify(r => r.TryReduceOfferStockAsync(100, 3), Times.Once());
        _uow.Products.Verify(r => r.TryReduceStockAsync(1, 3, It.IsAny<DateTime>()), Times.Once());

        var tx = Assert.Single(_uow.TransactionList);
        Assert.Equal("StockOut", tx.TransactionType);
        Assert.Equal(3, tx.Quantity);
        Assert.Equal(20, tx.PreviousQuantity); // 17 left + 3 taken
        Assert.Equal(100, tx.ProductSupplierId);
        Assert.Equal(RequestId, tx.PurchaseRequestId);
        Assert.Null(tx.PurchaseOrderId);
        Assert.Equal(ManagerId, tx.PerformedBy);
        Assert.Contains("Ravi Kumar", tx.Remarks);

        Assert.Equal(3, _request.Items.Single().QuantityIssued);
        _uow.VerifyCommitted(Times.Once());
    }

    [Fact]
    public async Task Approve_WithoutComments_IsAllowed()
    {
        Assert.True((await _service.ApproveAsync(ManagerId, RequestId, Comments(null))).Success);
    }

    [Fact]
    public async Task Approve_OnlyIssuesWhatIsStillDue()
    {
        var item = _request.Items.Single();
        item.QuantityIssued = 1;
        var fullyIssued = Build.RequestItem(2, Build.Offer(101, Build.Product(2, "Mouse"), Build.Supplier(2)), 2, issued: 2);
        _request.Items.Add(fullyIssued);

        await _service.ApproveAsync(ManagerId, RequestId, Comments(null));

        _uow.ProductSuppliers.Verify(r => r.TryReduceOfferStockAsync(100, 2), Times.Once());
        _uow.ProductSuppliers.Verify(r => r.TryReduceOfferStockAsync(101, It.IsAny<int>()), Times.Never());
        Assert.Equal(3, item.QuantityIssued);
    }

    [Fact]
    public async Task Approve_SupplierStockShort_IsConflictAndRolledBack()
    {
        _uow.ProductSuppliers.Setup(r => r.TryReduceOfferStockAsync(100, 3)).ReturnsAsync((int?)null);

        var result = await _service.ApproveAsync(ManagerId, RequestId, Comments(null));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("isn't enough stock of 'Laptop' from Acme", result.Message);
        _uow.Products.Verify(r => r.TryReduceStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>()), Times.Never());
        _uow.VerifyCommitted(Times.Never());
        Assert.Empty(_uow.TransactionList);
    }

    [Fact]
    public async Task Approve_ProductTotalShort_IsConflictAndRolledBack()
    {
        _uow.Products.Setup(r => r.TryReduceStockAsync(1, 3, It.IsAny<DateTime>())).ReturnsAsync((int?)null);

        var result = await _service.ApproveAsync(ManagerId, RequestId, Comments(null));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.VerifyCommitted(Times.Never());
    }

    [Fact]
    public async Task Approve_AlreadyDecidedInDatabase_IsConflictWithoutStockMoves()
    {
        _uow.PurchaseRequests.Setup(r => r.TryDecideAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(),
            It.IsAny<string?>(), It.IsAny<DateTime>())).ReturnsAsync(false);

        var result = await _service.ApproveAsync(ManagerId, RequestId, Comments(null));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("already decided", result.Message);
        _uow.ProductSuppliers.Verify(r => r.TryReduceOfferStockAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never());
        _uow.VerifyCommitted(Times.Never());
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("Rejected")]
    [InlineData("Cancelled")]
    public async Task Approve_NotPending_IsConflict(string status)
    {
        _request.Status = status;

        var result = await _service.ApproveAsync(ManagerId, RequestId, Comments(null));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.Uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task Approve_RequestOfAnotherTeam_IsNotFound()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: 1));

        var result = await _service.ApproveAsync(6, RequestId, Comments(null));

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    [Fact]
    public async Task Approve_MissingRequest_IsNotFound()
    {
        Assert.Equal(ServiceErrors.NotFound, (await _service.ApproveAsync(ManagerId, 404, Comments(null))).Error);
    }

    [Theory]
    [InlineData("Employee")]
    [InlineData("InventoryAdmin")]
    [InlineData("SystemAdmin")]
    public async Task Approve_ByNonManager_Throws(string role)
    {
        _uow.AddUser(Build.User(7, role));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.ApproveAsync(7, RequestId, Comments(null)));
    }

    [Fact]
    public async Task Approve_DatabaseError_IsConflictAndNothingCommitted()
    {
        _uow.PurchaseRequests.Setup(r => r.TryDecideAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(),
            It.IsAny<string?>(), It.IsAny<DateTime>())).ThrowsAsync(new InvalidOperationException("deadlock"));

        var result = await _service.ApproveAsync(ManagerId, RequestId, Comments(null));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("Nothing was changed", result.Message);
        _uow.VerifyCommitted(Times.Never());
    }

    [Fact]
    public async Task Approve_CancellationIsNotSwallowed()
    {
        _uow.PurchaseRequests.Setup(r => r.TryDecideAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(),
            It.IsAny<string?>(), It.IsAny<DateTime>())).ThrowsAsync(new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(() => _service.ApproveAsync(ManagerId, RequestId, Comments(null)));
    }

    // ---------------------------------------------------------------- Reject

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public async Task Reject_WithoutReason_IsValidationError(string? comments)
    {
        var result = await _service.RejectAsync(ManagerId, RequestId, Comments(comments));

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Equal("Please give a reason for rejecting this request.", result.Message);
    }

    [Fact]
    public async Task Reject_WithReason_DecidesWithoutTouchingStock()
    {
        var result = await _service.RejectAsync(ManagerId, RequestId, Comments("  Too   expensive "));

        Assert.True(result.Success);
        Assert.Contains("rejected", result.Message);
        _uow.PurchaseRequests.Verify(r => r.TryDecideAsync(RequestId, "Rejected", ManagerId, "Too expensive", It.IsAny<DateTime>()), Times.Once());
        _uow.ProductSuppliers.Verify(r => r.TryReduceOfferStockAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never());
        Assert.Empty(_uow.TransactionList);
        _uow.VerifyCommitted(Times.Once());
    }

    [Fact]
    public async Task Decide_CommentsTooLong_IsValidationError()
    {
        var result = await _service.RejectAsync(ManagerId, RequestId, Comments(new string('x', 501)));

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Contains("500", result.Message);
    }

    // ---------------------------------------------------------------- Queries

    [Fact]
    public async Task GetRequestForApproval_OwnTeam_ReturnsDetails()
    {
        var details = await _service.GetRequestForApprovalAsync(ManagerId, RequestId);

        Assert.Equal(RequestId, details.RequestId);
        Assert.Single(details.Items);
    }

    [Fact]
    public async Task GetRequestForApproval_AnotherTeam_Throws()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: 1));

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetRequestForApprovalAsync(6, RequestId));
    }

    [Fact]
    public async Task GetPendingRequestsForMyTeam_MapsRows()
    {
        _uow.PurchaseRequests.Setup(r => r.GetPendingForManagerAsync(ManagerId))
            .ReturnsAsync(new List<PurchaseRequest> { _request });

        var rows = await _service.GetPendingRequestsForMyTeamAsync(ManagerId);

        var row = Assert.Single(rows);
        Assert.Equal("Ravi Kumar", row.EmployeeName);
        Assert.Equal(150m, row.EstimatedTotal);
    }

    [Fact]
    public async Task GetTeamRequests_ScopesToManager()
    {
        _uow.PurchaseRequests.Setup(r => r.GetPagedAsync(It.IsAny<PageQuery>(), It.IsAny<int?>(), It.IsAny<int?>(),
                It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string?>()))
            .ReturnsAsync(new PagedResult<PurchaseRequest>());
        var page = new PageQuery();

        await _service.GetTeamRequestsAsync(ManagerId, page, status: "Approved", search: " ravi ");

        _uow.PurchaseRequests.Verify(r => r.GetPagedAsync(page, null, ManagerId, "Approved", null, null, "ravi"), Times.Once());
    }
}
