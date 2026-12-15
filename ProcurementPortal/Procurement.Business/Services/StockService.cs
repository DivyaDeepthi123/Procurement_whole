using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Constants;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class StockService : IStockService
{
    private const int RemarksMaxLength = 300;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<StockService> _logger;

    public StockService(IUnitOfWork uow, ILogger<StockService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    public async Task<ServiceResult> RecordStockInAsync(int actorId, int productSupplierId, StockDto.StockIn dto)
    {
        var actor = await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        if (dto.Quantity <= 0)
            return ServiceResult.Fail("Quantity must be greater than 0.");

        var remarks = CleanOptional(dto.Remarks);
        var remarksError = CheckOptional(remarks, "Remarks", RemarksMaxLength);
        if (remarksError is not null)
            return ServiceResult.Fail(remarksError);

        var offer = await _uow.ProductSuppliers.GetWithDetailsAsync(productSupplierId);
        if (offer is null)
            return ServiceResult.NotFound($"Supplier offer {productSupplierId} was not found.");

        // The database requires a StockIn to name the purchase order the goods arrived on.
        var order = await _uow.PurchaseOrders.GetWithDetailsAsync(dto.PurchaseOrderId);
        if (order is null)
            return ServiceResult.Fail($"Purchase order {dto.PurchaseOrderId} was not found.");
        if (order.Status != PurchaseOrderStatuses.Ordered)
            return ServiceResult.Conflict($"Purchase order {order.OrderNumber} is {order.Status}; stock can only be received on an Ordered purchase order.");
        if (order.SupplierId != offer.SupplierId)
            return ServiceResult.Fail($"Purchase order {order.OrderNumber} was placed with a different supplier.");

        var orderedQuantity = order.Items.Where(i => i.ProductId == offer.ProductId).Sum(i => i.QuantityOrdered);
        if (orderedQuantity == 0)
            return ServiceResult.Fail($"Purchase order {order.OrderNumber} does not include '{offer.Product.ProductName}'.");

        // Never receive more than was ordered on this purchase order.
        var alreadyReceived = (await _uow.InventoryTransactions.GetByPurchaseOrderAsync(order.PurchaseOrderId))
            .Where(t => t.ProductId == offer.ProductId && t.TransactionType == "StockIn")
            .Sum(t => t.Quantity);
        var remaining = orderedQuantity - alreadyReceived;
        if (dto.Quantity > remaining)
            return ServiceResult.Conflict(remaining <= 0
                ? $"All {orderedQuantity} units of '{offer.Product.ProductName}' on {order.OrderNumber} have already been received."
                : $"Only {remaining} more unit(s) of '{offer.Product.ProductName}' are due on {order.OrderNumber}.");

        var now = DateTime.Now;
        var product = offer.Product;
        var transaction = new InventoryTransaction
        {
            ProductId = product.ProductId,
            TransactionType = "StockIn",
            Quantity = dto.Quantity,
            PreviousQuantity = product.AvailableQuantity,
            PurchaseOrderId = order.PurchaseOrderId,
            PurchaseRequestId = null,
            Remarks = remarks ?? $"Received from {offer.Supplier.SupplierName} on {order.OrderNumber}",
            PerformedBy = actor.UserId,
            TransactionDate = now
        };

        product.AvailableQuantity += dto.Quantity;
        product.UpdatedAt = now;
        await _uow.InventoryTransactions.AddAsync(transaction);

        // The stock change and its transaction are written by one SaveChanges: one database transaction.
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult.Conflict(saveError);

        _logger.LogInformation("User {ActorId} received {Quantity} unit(s) of product {ProductId} on purchase order {PurchaseOrderId}.",
            actorId, dto.Quantity, product.ProductId, order.PurchaseOrderId);
        return ServiceResult.Ok(
            $"{dto.Quantity} unit(s) of '{product.ProductName}' received. Stock is now {product.AvailableQuantity}.");
    }

    public async Task<List<StockDto.ReorderItem>> GetReorderListAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var offers = await _uow.ProductSuppliers.GetActiveWithDetailsAsync();
        return offers
            .Where(ps => ps.Product.AvailableQuantity < ps.Product.ReorderLevel)
            .OrderBy(ps => ps.Product.AvailableQuantity)
            .ThenBy(ps => ps.Product.ProductName)
            .ThenByDescending(ps => ps.IsPreferred)
            .Select(ps => new StockDto.ReorderItem
            {
                ProductSupplierId = ps.ProductSupplierId,
                ProductId = ps.ProductId,
                ProductName = ps.Product.ProductName,
                SKU = ps.Product.SKU,
                SupplierId = ps.SupplierId,
                SupplierName = ps.Supplier.SupplierName,
                SupplierPrice = ps.SupplierPrice,
                IsPreferred = ps.IsPreferred,
                AvailableQuantity = ps.Product.AvailableQuantity,
                ReorderLevel = ps.Product.ReorderLevel
            })
            .ToList();
    }

    public async Task<List<StockDto.TransactionItem>> GetTransactionsAsync(int actorId, DateTime? from = null, DateTime? to = null, int? productId = null)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var fromDate = from?.Date;
        var toEnd = to?.Date.AddDays(1).AddTicks(-1);   // include the whole "to" day
        if (fromDate > toEnd)
            throw new ArgumentException("The start date must be on or before the end date.");

        var transactions = await _uow.InventoryTransactions.GetFilteredAsync(from: fromDate, to: toEnd, productId: productId);
        return transactions.Select(t => new StockDto.TransactionItem
        {
            TransactionId = t.TransactionId,
            TransactionDate = t.TransactionDate,
            ProductId = t.ProductId,
            ProductName = t.Product.ProductName,
            TransactionType = t.TransactionType,
            Quantity = t.Quantity,
            PreviousQuantity = t.PreviousQuantity,
            NewQuantity = t.TransactionType == "StockIn" ? t.PreviousQuantity + t.Quantity : t.PreviousQuantity - t.Quantity,
            PurchaseOrderId = t.PurchaseOrderId,
            PurchaseRequestId = t.PurchaseRequestId,
            Remarks = t.Remarks,
            PerformedByName = t.PerformedByUser.FullName
        }).ToList();
    }
}
