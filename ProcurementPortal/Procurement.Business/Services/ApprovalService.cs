using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class ApprovalService : IApprovalService
{
    private const int CommentsMaxLength = 500;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<ApprovalService> _logger;

    public ApprovalService(IUnitOfWork uow, ILogger<ApprovalService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    // ================================================================ Queries

    public async Task<List<PurchaseRequestDto.ListItem>> GetPendingRequestsForMyTeamAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "Manager");

        var requests = await _uow.PurchaseRequests.GetPendingForManagerAsync(actorId);
        return requests.Select(PurchaseRequestMapper.ToListItem).ToList();
    }

    public async Task<PurchaseRequestDto.Details> GetRequestForApprovalAsync(int actorId, int requestId)
    {
        await RequireActorAsync(_uow, actorId, "Manager");

        var request =
            await GetTeamRequestAsync(actorId, requestId)
            ?? throw new KeyNotFoundException($"Request {requestId} was not found.");
        return PurchaseRequestMapper.ToDetails(request);
    }

    public async Task<List<PurchaseRequestDto.ListItem>> GetMyDecisionsAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "Manager");

        var requests = await _uow.PurchaseRequests.GetReviewedByApproverAsync(actorId);
        return requests.Select(PurchaseRequestMapper.ToListItem).ToList();
    }

    public async Task<PagedResult<PurchaseRequestDto.ListItem>> GetTeamRequestsAsync(
        int actorId,
        PageQuery page,
        string? status = null,
        string? search = null
    )
    {
        await RequireActorAsync(_uow, actorId, "Manager");

        // Every request of everyone who reports to the actor now, in any status (cancelled ones included).
        var requests = await _uow.PurchaseRequests.GetPagedAsync(
            page,
            managerId: actorId,
            status: CleanOptional(status),
            search: CleanOptional(search)
        );
        return requests.Map(PurchaseRequestMapper.ToListItem);
    }

    // ================================================================ Decisions

    public Task<ServiceResult> ApproveAsync(int actorId, int requestId, ApprovalDto.Decision dto) =>
        DecideAsync(actorId, requestId, "Approved", dto.Comments, commentsRequired: false);

    public Task<ServiceResult> RejectAsync(int actorId, int requestId, ApprovalDto.Decision dto) =>
        DecideAsync(actorId, requestId, "Rejected", dto.Comments, commentsRequired: true);

    // newStatus is only ever "Approved" or "Rejected" (set by the two methods above).
    private async Task<ServiceResult> DecideAsync(
        int actorId,
        int requestId,
        string newStatus,
        string? rawComments,
        bool commentsRequired
    )
    {
        var manager = await RequireActorAsync(_uow, actorId, "Manager");

        var comments = CleanOptional(rawComments);
        if (commentsRequired && comments is null)
            return ServiceResult.Fail("Please give a reason for rejecting this request.");
        var commentsError = CheckOptional(comments, "Comments", CommentsMaxLength);
        if (commentsError is not null)
            return ServiceResult.Fail(commentsError);

        // Someone else's team's request is reported exactly like a missing one.
        var request = await GetTeamRequestAsync(actorId, requestId);
        if (request is null)
            return ServiceResult.NotFound($"Request {requestId} was not found.");

        if (request.Status != "Pending")
            return ServiceResult.Conflict(
                $"Request {request.RequestNumber} is already {request.Status} and can't be {newStatus.ToLowerInvariant()}."
            );

        // Approving issues stock, so every product and supplier on the request must still be active. Rejecting is always
        // allowed, so a request that can no longer be approved can still be closed.
        if (newStatus == "Approved")
        {
            var inactiveError = CheckStillActive(request);
            if (inactiveError is not null)
                return ServiceResult.Conflict(inactiveError);
        }

        var now = DateTime.Now;
        try
        {
            // Everything below commits together or not at all: leaving this block without CommitAsync
            // (a failed check or an error) rolls every change back.
            await using var transaction = await _uow.BeginTransactionAsync();

            // 1. The decision, checked again in the database: it only happens if the request is STILL Pending,
            //    so a double click or a second manager can't decide it twice. It also locks the request row.
            if (!await _uow.PurchaseRequests.TryDecideAsync(requestId, newStatus, manager.UserId, comments, now))
                return ServiceResult.Conflict(
                    $"Request {request.RequestNumber} was already decided a moment ago. Please refresh the page."
                );

            // 2. Approval issues the goods: every line is taken out of the stock of the supplier it was
            //    requested from (and out of the product total), with a StockOut transaction per line.
            if (newStatus == "Approved")
            {
                var stockError = await IssueStockAsync(request, manager.UserId, now);
                if (stockError is not null)
                    return ServiceResult.Conflict(stockError);
            }

            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Saving the decision on purchase request {RequestId} failed.", requestId);
            return ServiceResult.Conflict(
                "The decision could not be saved because of a database error. Nothing was changed. Please try again."
            );
        }

        _logger.LogInformation(
            "Manager {ActorId} {Decision} purchase request {RequestId}.",
            actorId,
            newStatus.ToLowerInvariant(),
            requestId
        );
        return ServiceResult.Ok(
            newStatus == "Approved"
                ? $"Request {request.RequestNumber} from {request.Employee.FullName} was approved and its items were taken out of stock."
                : $"Request {request.RequestNumber} from {request.Employee.FullName} was rejected."
        );
    }

    // Takes each line's quantity out of its supplier offer's stock and the product total (each a single SQL
    // statement that only succeeds if enough is in stock right now), records a StockOut transaction per line
    // and marks the lines issued. Returns an error message when a line is short; the caller then rolls back.
    private async Task<string?> IssueStockAsync(PurchaseRequest request, int managerId, DateTime now)
    {
        var stockOuts = new List<InventoryTransaction>();
        foreach (var item in request.Items)
        {
            var quantity = item.Quantity - item.QuantityIssued;
            if (quantity <= 0)
                continue;

            var offerId = item.ProductSupplier.ProductSupplierId;
            var shortMessage =
                $"There isn't enough stock of '{item.Product.ProductName}' from {item.Supplier.SupplierName} "
                + $"to approve {quantity} unit(s). The request was not approved; it stays Pending.";

            if (await _uow.ProductSuppliers.TryReduceOfferStockAsync(offerId, quantity) is null)
                return shortMessage;
            var left = await _uow.Products.TryReduceStockAsync(item.ProductId, quantity, now);
            if (left is null)
                return shortMessage;

            stockOuts.Add(
                new InventoryTransaction
                {
                    ProductId = item.ProductId,
                    ProductSupplierId = offerId,
                    TransactionType = "StockOut",
                    Quantity = quantity,
                    PreviousQuantity = left.Value + quantity,
                    PurchaseOrderId = null,
                    PurchaseRequestId = request.RequestId,
                    Remarks = $"Issued to {request.Employee.FullName} on approval of {request.RequestNumber}",
                    PerformedBy = managerId,
                    TransactionDate = now,
                }
            );
            item.QuantityIssued += quantity;
        }

        await _uow.InventoryTransactions.AddRangeAsync(stockOuts);
        return await TrySaveAsync(_uow, _logger);
    }

    // ================================================================ Helpers

    // Every line's product, supplier and supplier offer must still be active to approve. (A deactivated
    // employee's requests never get this far: GetTeamRequestAsync hides them.)
    private static string? CheckStillActive(PurchaseRequest request)
    {
        foreach (var item in request.Items)
        {
            if (!item.Product.IsActive)
                return $"'{item.Product.ProductName}' has been deactivated, so request {request.RequestNumber} can't be approved. You can reject it.";
            if (!item.Supplier.IsActive || !item.ProductSupplier.IsActive)
                return $"'{item.Product.ProductName}' from {item.Supplier.SupplierName} is no longer available, so request {request.RequestNumber} can't be approved. You can reject it.";
        }
        return null;
    }

    // The request (with Employee and items) only if its employee is active and reports to the actor; otherwise
    // null. A deactivated employee's requests are hidden from the manager like missing ones.
    private async Task<PurchaseRequest?> GetTeamRequestAsync(int actorId, int requestId)
    {
        var request = await _uow.PurchaseRequests.GetWithDetailsAsync(requestId);
        return request is not null && request.Employee.ManagerId == actorId && request.Employee.IsActive
            ? request
            : null;
    }
}
