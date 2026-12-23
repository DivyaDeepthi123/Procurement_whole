using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class PurchaseRequestServiceTests
{
    private const int ManagerId = 5;
    private const int EmployeeId = 10;
    private readonly FakeUnitOfWork _uow = new();
    private readonly PurchaseRequestService _service;
    private readonly User _employee;
    private readonly User _manager;
    private readonly Product _laptop = Build.Product(1, "Laptop");
    private readonly Supplier _acme = Build.Supplier(1, "Acme");
    private readonly ProductSupplier _offer;

    public PurchaseRequestServiceTests()
    {
        _manager = _uow.AddUser(Build.User(ManagerId, "Manager", managerId: 1));
        _employee = _uow.AddUser(Build.User(EmployeeId, "Employee", managerId: ManagerId, firstName: "Ravi", lastName: "Kumar"));
        _offer = Build.Offer(100, _laptop, _acme, price: 50m, stock: 10);
        _uow.OfferList.Add(_offer);
        _service = new PurchaseRequestService(_uow.Object, NullLogger<PurchaseRequestService>.Instance);
    }

    private static DateOnly NextWeek => DateOnly.FromDateTime(DateTime.Today.AddDays(7));

    private static PurchaseRequestDto.Create NewRequest(params (int OfferId, int Qty)[] lines) => new()
    {
        RequiredDate = NextWeek,
        Items = lines.Select(l => new PurchaseRequestDto.ItemInput { ProductSupplierId = l.OfferId, Quantity = l.Qty }).ToList(),
    };

    private static PurchaseRequestDto.Update Lines(params (int OfferId, int Qty)[] lines) => new()
    {
        Items = lines.Select(l => new PurchaseRequestDto.ItemInput { ProductSupplierId = l.OfferId, Quantity = l.Qty }).ToList(),
    };

    // ---------------------------------------------------------------- Create

    [Fact]
    public async Task Create_SubmitsPendingRequestWithLockedPrices()
    {
        var dto = NewRequest((100, 2));
        dto.Description = "  For the  new hire ";

        var result = await _service.CreateRequestAsync(EmployeeId, dto);

        Assert.True(result.Success);
        var request = Assert.Single(_uow.RequestList);
        Assert.Equal($"PR-{DateTime.Now.Year}-0001", request.RequestNumber);
        Assert.Equal("Pending", request.Status);
        Assert.Equal(EmployeeId, request.EmployeeId);
        Assert.Null(request.ApproverId);
        Assert.Equal("For the new hire", request.Description);
        Assert.Equal(100m, request.EstimatedTotal);
        var item = Assert.Single(request.Items);
        Assert.Equal(50m, item.UnitPrice);
        Assert.Equal(0, item.QuantityIssued);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Create_NextNumberFollowsLatestOfTheYear()
    {
        var prefix = $"PR-{DateTime.Now.Year}-";
        _uow.PurchaseRequests.Setup(r => r.GetLatestRequestNumberAsync(prefix)).ReturnsAsync(prefix + "0041");

        await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)));

        Assert.Equal(prefix + "0042", _uow.RequestList.Single().RequestNumber);
    }

    [Fact]
    public async Task Create_ByManager_Throws()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.CreateRequestAsync(ManagerId, NewRequest((100, 1))));
    }

    [Fact]
    public async Task Create_ManagerInactive_IsConflict()
    {
        _manager.IsActive = false;

        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("active manager", result.Message);
    }

    [Fact]
    public async Task Create_NoManager_IsConflict()
    {
        _employee.ManagerId = null;

        Assert.Equal(ServiceErrors.Conflict, (await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)))).Error);
    }

    [Fact]
    public async Task Create_ManagerIsNotAManager_IsConflict()
    {
        _uow.AddUser(Build.User(6, "InventoryAdmin"));
        _employee.ManagerId = 6;

        Assert.Equal(ServiceErrors.Conflict, (await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)))).Error);
    }

    [Fact]
    public async Task Create_RequiredDateInPast_IsValidationError()
    {
        var dto = NewRequest((100, 1));
        dto.RequiredDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));

        var result = await _service.CreateRequestAsync(EmployeeId, dto);

        Assert.Equal("Required date can't be in the past.", result.Message);
    }

    [Fact]
    public async Task Create_RequiredDateToday_IsAllowed()
    {
        var dto = NewRequest((100, 1));
        dto.RequiredDate = DateOnly.FromDateTime(DateTime.Today);

        Assert.True((await _service.CreateRequestAsync(EmployeeId, dto)).Success);
    }

    [Fact]
    public async Task Create_DescriptionTooLong_IsValidationError()
    {
        var dto = NewRequest((100, 1));
        dto.Description = new string('x', 501);

        Assert.Equal(ServiceErrors.Validation, (await _service.CreateRequestAsync(EmployeeId, dto)).Error);
    }

    [Fact]
    public async Task Create_NoItems_IsValidationError()
    {
        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest());

        Assert.Equal("A request must have at least one item.", result.Message);
    }

    [Fact]
    public async Task Create_SameOfferTwice_IsValidationError()
    {
        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1), (100, 2)));

        Assert.Equal(ServiceErrors.Validation, result.Error);
        Assert.Contains("more than once", result.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task Create_QuantityNotPositive_IsValidationError(int quantity)
    {
        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest((100, quantity)));

        Assert.Equal("Each item's quantity must be greater than 0.", result.Message);
    }

    [Fact]
    public async Task Create_UnknownOffer_IsValidationError()
    {
        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest((999, 1)));

        Assert.Equal("Item 999 was not found in the catalog.", result.Message);
    }

    [Fact]
    public async Task Create_InactiveProduct_IsConflict()
    {
        _laptop.IsActive = false;

        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Equal("'Laptop' is no longer available.", result.Message);
    }

    [Fact]
    public async Task Create_InactiveSupplier_IsConflict()
    {
        _acme.IsActive = false;

        Assert.Equal(ServiceErrors.Conflict, (await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)))).Error);
    }

    [Fact]
    public async Task Create_InactiveOffer_IsConflict()
    {
        _offer.IsActive = false;

        Assert.Equal(ServiceErrors.Conflict, (await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)))).Error);
    }

    [Fact]
    public async Task Create_OutOfStock_IsConflict()
    {
        _offer.QuantityInStock = 0;

        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.EndsWith("is out of stock.", result.Message);
    }

    [Fact]
    public async Task Create_MoreThanInStock_IsConflictWithoutRevealingStock()
    {
        var result = await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 11)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("isn't enough stock", result.Message);
        Assert.DoesNotContain("10", result.Message);
    }

    [Fact]
    public async Task Create_ExactlyAllStock_IsAllowed()
    {
        Assert.True((await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 10)))).Success);
    }

    [Fact]
    public async Task Create_SaveRefused_IsConflict()
    {
        _uow.SaveThrows(new DbUpdateException("refused"));

        Assert.Equal(ServiceErrors.Conflict, (await _service.CreateRequestAsync(EmployeeId, NewRequest((100, 1)))).Error);
    }

    // ---------------------------------------------------------------- Update

    private PurchaseRequest AddRequest(string status = "Pending", int employeeId = EmployeeId, params PurchaseRequestItem[] items)
    {
        var owner = _uow.UserList.Single(u => u.UserId == employeeId);
        var request = Build.Request(200, owner, status, items.Length > 0 ? items : new[] { Build.RequestItem(1, _offer, 3, unitPrice: 40m) });
        _uow.RequestList.Add(request);
        return request;
    }

    [Fact]
    public async Task Update_ChangedQuantity_KeepsLockedPrice()
    {
        var request = AddRequest();

        var result = await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 5)));

        Assert.True(result.Success);
        var item = Assert.Single(request.Items);
        Assert.Equal(5, item.Quantity);
        Assert.Equal(40m, item.UnitPrice);
        Assert.Equal(200m, item.TotalPrice);
        Assert.Equal(200m, request.EstimatedTotal);
        Assert.NotNull(request.UpdatedAt);
    }

    [Fact]
    public async Task Update_SameLines_DoesNotSave()
    {
        AddRequest();

        var result = await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 3)));

        Assert.StartsWith("No changes", result.Message);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Update_NewLine_TakesCurrentPriceAndOldLineLeftOutIsRemoved()
    {
        var mouse = Build.Product(2, "Mouse");
        var mouseOffer = Build.Offer(101, mouse, _acme, price: 15m, stock: 5);
        _uow.OfferList.Add(mouseOffer);
        var request = AddRequest();

        var result = await _service.UpdateRequestAsync(EmployeeId, 200, Lines((101, 2)));

        Assert.True(result.Success);
        var item = Assert.Single(request.Items);
        Assert.Equal(2, item.ProductId);
        Assert.Equal(15m, item.UnitPrice);
        Assert.Equal(30m, request.EstimatedTotal);
    }

    [Fact]
    public async Task Update_LoweringQuantityOfOutOfStockLine_IsAllowed()
    {
        _offer.QuantityInStock = 0;
        AddRequest();

        Assert.True((await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 2)))).Success);
    }

    [Fact]
    public async Task Update_RaisingQuantityAboveStock_IsConflict()
    {
        AddRequest();

        var result = await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 11)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Update_ExistingLineOnInactiveOffer_CanStillBeChanged()
    {
        _offer.IsActive = false;
        AddRequest();

        Assert.True((await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 2)))).Success);
    }

    [Fact]
    public async Task Update_NewLineOnInactiveOffer_IsConflict()
    {
        var mouseOffer = Build.Offer(101, Build.Product(2, "Mouse"), _acme, stock: 5, active: false);
        _uow.OfferList.Add(mouseOffer);
        AddRequest();

        var result = await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 3), (101, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
    }

    [Fact]
    public async Task Update_SomeoneElsesRequest_IsNotFound()
    {
        _uow.AddUser(Build.User(11, "Employee", managerId: ManagerId));
        AddRequest(employeeId: 11);

        var result = await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 1)));

        Assert.Equal(ServiceErrors.NotFound, result.Error);
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("Rejected")]
    [InlineData("Cancelled")]
    public async Task Update_NotPending_IsConflict(string status)
    {
        AddRequest(status);

        var result = await _service.UpdateRequestAsync(EmployeeId, 200, Lines((100, 1)));

        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Contains("can no longer be changed", result.Message);
    }

    [Fact]
    public async Task Update_NoLines_IsValidationError()
    {
        AddRequest();

        Assert.Equal(ServiceErrors.Validation, (await _service.UpdateRequestAsync(EmployeeId, 200, Lines())).Error);
    }

    // ---------------------------------------------------------------- Cancel

    [Fact]
    public async Task Cancel_PendingRequest_IsCancelled()
    {
        var request = AddRequest();

        var result = await _service.CancelRequestAsync(EmployeeId, 200);

        Assert.True(result.Success);
        Assert.Equal("Cancelled", request.Status);
        Assert.NotNull(request.UpdatedAt);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Cancel_ApprovedRequest_IsConflict()
    {
        AddRequest("Approved");

        Assert.Equal(ServiceErrors.Conflict, (await _service.CancelRequestAsync(EmployeeId, 200)).Error);
    }

    [Fact]
    public async Task Cancel_Missing_IsNotFound()
    {
        Assert.Equal(ServiceErrors.NotFound, (await _service.CancelRequestAsync(EmployeeId, 404)).Error);
    }

    // ---------------------------------------------------------------- Queries

    [Fact]
    public async Task GetMyRequestById_Own_ReturnsDetails()
    {
        AddRequest();

        var details = await _service.GetMyRequestByIdAsync(EmployeeId, 200);

        Assert.Equal("Ravi Kumar", details.EmployeeName);
        Assert.Equal("Laptop", Assert.Single(details.Items).ProductName);
    }

    [Fact]
    public async Task GetMyRequestById_SomeoneElses_Throws()
    {
        _uow.AddUser(Build.User(11, "Employee", managerId: ManagerId));
        AddRequest(employeeId: 11);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetMyRequestByIdAsync(EmployeeId, 200));
    }

    [Fact]
    public async Task GetMyRequestsPage_FiltersByActorAndCleansText()
    {
        _uow.PurchaseRequests.Setup(r => r.GetPagedAsync(It.IsAny<PageQuery>(), It.IsAny<int?>(), It.IsAny<int?>(),
                It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<string?>()))
            .ReturnsAsync(new PagedResult<PurchaseRequest>());
        var page = new PageQuery();

        await _service.GetMyRequestsPageAsync(EmployeeId, page, status: " Pending ", search: " ");

        _uow.PurchaseRequests.Verify(r => r.GetPagedAsync(page, EmployeeId, null, "Pending", null, null, null), Times.Once());
    }

    [Fact]
    public async Task GetAllRequests_RequiresSystemAdmin()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.GetAllRequestsAsync(EmployeeId));
    }

    [Fact]
    public async Task GetAllRequests_FromAfterTo_Throws()
    {
        _uow.AddUser(Build.User(1, "SystemAdmin"));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetAllRequestsAsync(1, from: new DateTime(2026, 2, 2), to: new DateTime(2026, 2, 1)));
    }
}
