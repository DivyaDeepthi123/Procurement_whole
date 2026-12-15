using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class DeliveryService : IDeliveryService
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<DeliveryService> _logger;

    public DeliveryService(IUnitOfWork uow, ILogger<DeliveryService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    public async Task<List<PurchaseRequestDto.ListItem>> GetApprovedRequestsAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var requests = await _uow.PurchaseRequests.GetApprovedAwaitingIssueAsync();
        return requests.Select(PurchaseRequestMapper.ToListItem).ToList();
    }

    public async Task<ServiceResult> MarkDeliveredAsync(int actorId, int requestId)
    {
        var actor = await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var request = await _uow.PurchaseRequests.GetWithDetailsAsync(requestId);
        if (request is null)
            return ServiceResult.NotFound($"Request {requestId} was not found.");

        if (request.Status != "Approved")
            return ServiceResult.Conflict($"Request {request.RequestNumber} is {request.Status}; only Approved requests can be delivered.");

        // What is still to be issued on each line (all of it, unless part was issued before).
        var lines = request.Items
            .Select(item => (Item: item, Quantity: item.Quantity - item.QuantityIssued))
            .Where(line => line.Quantity > 0)
            .ToList();
        if (lines.Count == 0)
            return ServiceResult.Conflict($"Request {request.RequestNumber} has nothing left to deliver.");

        var now = DateTime.Now;
        try
        {
            // Everything below commits together or not at all: leaving this block without CommitAsync
            // (a failed check or an error) rolls every change back.
            await using var transaction = await _uow.BeginTransactionAsync();

            // 1. Status first, checked again in the database: only succeeds if the request is STILL Approved.
            //    It also locks the request row until commit, so a second click waits and then finds it Delivered.
            if (!await _uow.PurchaseRequests.TryChangeStatusAsync(requestId, "Approved", "Delivered", now))
                return ServiceResult.Conflict($"Request {request.RequestNumber} was already delivered or changed a moment ago. Please refresh the page.");

            // 2. Stock, one line at a time. Each reduction only happens if enough is available right now.
            var stockOuts = new List<InventoryTransaction>();
            foreach (var (item, quantity) in lines)
            {
                var left = await _uow.Products.TryReduceStockAsync(item.ProductId, quantity, now);
                if (left is null)
                    return ServiceResult.Conflict(
                        $"Not enough stock of '{item.Product.ProductName}' (from {item.Supplier.SupplierName}) to deliver {quantity} unit(s). Nothing was delivered.");

                stockOuts.Add(new InventoryTransaction
                {
                    ProductId = item.ProductId,
                    TransactionType = "StockOut",
                    Quantity = quantity,
                    PreviousQuantity = left.Value + quantity,
                    PurchaseOrderId = null,
                    PurchaseRequestId = request.RequestId,
                    Remarks = $"Issued to {request.Employee.FullName} for {request.RequestNumber}",
                    PerformedBy = actor.UserId,
                    TransactionDate = now
                });
            }

            // 3. Record what was issued and the stock history, then commit everything at once.
            foreach (var (item, quantity) in lines)
                item.QuantityIssued += quantity;
            await _uow.InventoryTransactions.AddRangeAsync(stockOuts);

            if (await TrySaveAsync(_uow, _logger) is { } saveError)
                return ServiceResult.Conflict(saveError);

            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Delivering purchase request {RequestId} failed.", requestId);
            return ServiceResult.Conflict("The delivery could not be saved because of a database error. Nothing was delivered. Please try again.");
        }

        _logger.LogInformation("User {ActorId} delivered purchase request {RequestId} ({LineCount} line(s)).",
            actorId, requestId, lines.Count);
        return ServiceResult.Ok($"Request {request.RequestNumber} was delivered to {request.Employee.FullName}.");
    }

    public async Task<List<DeliveryDto.DeliveredRequest>> GetDeliveredRequestsAsync(int actorId, DateTime? from = null, DateTime? to = null)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var fromDate = from?.Date;
        var toEnd = to?.Date.AddDays(1).AddTicks(-1);   // include the whole "to" day
        if (fromDate > toEnd)
            throw new ArgumentException("The start date must be on or before the end date.");

        var requests = await _uow.PurchaseRequests.GetDeliveredAsync(fromDate, toEnd);
        return requests.Select(r =>
        {
            var item = PurchaseRequestMapper.Fill(r, new DeliveryDto.DeliveredRequest());
            item.DeliveredAt = r.UpdatedAt;
            return item;
        }).ToList();
    }
}
