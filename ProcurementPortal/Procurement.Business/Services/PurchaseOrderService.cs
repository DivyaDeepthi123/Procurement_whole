using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.Constants;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class PurchaseOrderService : IPurchaseOrderService
{
    // How many order numbers to try when another order takes the same number at the same moment.
    private const int OrderNumberAttempts = 3;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<PurchaseOrderService> _logger;

    public PurchaseOrderService(IUnitOfWork uow, ILogger<PurchaseOrderService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    // One posted line, with its product and this supplier's offer for it (null if the supplier doesn't offer it).
    private sealed record Line(Product Product, ProductSupplier? Offer, int Quantity);

    // ================================================================ Actions

    public async Task<ServiceResult<int>> CreatePurchaseOrderAsync(int actorId, PurchaseOrderDto.Create dto)
    {
        var actor = await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var supplier = await _uow.Suppliers.GetByIdAsync(dto.SupplierId);
        if (supplier is null)
            return ServiceResult<int>.Fail($"Supplier {dto.SupplierId} was not found.");
        if (!supplier.IsActive)
            return ServiceResult<int>.Conflict(
                $"Supplier '{supplier.SupplierName}' is inactive. Orders can only be placed with active suppliers."
            );

        var (lines, linesError) = await LoadLinesAsync(supplier, dto.Items);
        if (linesError is not null)
            return ServiceResult<int>.Fail(linesError);

        // Every line is new here: each must be orderable from this supplier right now.
        foreach (var line in lines)
        {
            var error = CheckOrderable(line, supplier);
            if (error is not null)
                return ServiceResult<int>.Conflict(error);
        }

        var now = DateTime.Now;
        var order = new PurchaseOrder
        {
            SupplierId = supplier.SupplierId,
            Status = PurchaseOrderStatuses.Ordered,
            CreatedBy = actor.UserId,
            CreatedAt = now,
        };

        // The price is locked now: later changes to the supplier's price don't touch this order.
        foreach (var line in lines)
        {
            var unitPrice = line.Offer!.SupplierPrice;
            order.Items.Add(
                new PurchaseOrderItem
                {
                    ProductId = line.Product.ProductId,
                    QuantityOrdered = line.Quantity,
                    UnitPrice = unitPrice,
                    TotalPrice = line.Quantity * unitPrice,
                }
            );
        }
        order.TotalAmount = order.Items.Sum(i => i.TotalPrice);

        await _uow.PurchaseOrders.AddAsync(order);

        // The order and its items are written by one SaveChanges: one database transaction.
        // OrderNumber is unique: if another order takes the same number at the same moment, take the next one.
        string? saveError = null;
        for (var attempt = 1; attempt <= OrderNumberAttempts; attempt++)
        {
            order.OrderNumber = await NextOrderNumberAsync(now.Year);
            try
            {
                await _uow.SaveChangesAsync();
                saveError = null;
                break;
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                _logger.LogInformation(
                    "Order number {OrderNumber} was taken at the same moment; trying the next one.",
                    order.OrderNumber
                );
                saveError = "Another order was created at the same moment. Please try again.";
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Saving a new purchase order failed.");
                saveError = SaveErrorMessage(ex);
                break;
            }
        }
        if (saveError is not null)
            return ServiceResult<int>.Conflict(saveError);

        _logger.LogInformation(
            "User {ActorId} created purchase order {PurchaseOrderId} ({OrderNumber}) with {ItemCount} item(s).",
            actorId,
            order.PurchaseOrderId,
            order.OrderNumber,
            order.Items.Count
        );
        return ServiceResult<int>.Ok(
            order.PurchaseOrderId,
            $"Purchase order {order.OrderNumber} was placed with {supplier.SupplierName}. Total: {order.TotalAmount:N2}."
        );
    }

    public async Task<ServiceResult> UpdatePurchaseOrderAsync(
        int actorId,
        int purchaseOrderId,
        PurchaseOrderDto.Update dto
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var order = await _uow.PurchaseOrders.GetWithDetailsAsync(purchaseOrderId);
        if (order is null)
            return ServiceResult.NotFound($"Purchase order {purchaseOrderId} was not found.");
        if (order.Status != PurchaseOrderStatuses.Ordered)
            return ServiceResult.Conflict(
                $"Purchase order {order.OrderNumber} is {order.Status} and can no longer be changed."
            );
        if (!order.Supplier.IsActive)
            return ServiceResult.Conflict(
                $"Supplier {order.Supplier.SupplierName} is inactive, so purchase order {order.OrderNumber} can't be changed. Reactivate the supplier or cancel the order."
            );

        // The supplier stays the same: lines are always checked against the order's own supplier.
        var (lines, linesError) = await LoadLinesAsync(order.Supplier, dto.Items);
        if (linesError is not null)
            return ServiceResult.Fail(linesError);

        // Goods already received on the order (StockIn transactions) can't be taken off it.
        var received = await ReceivedByProductAsync(order.PurchaseOrderId);

        var keep = new List<PurchaseOrderItem>();
        var changed = false;
        foreach (var line in lines)
        {
            var item = order.Items.FirstOrDefault(i => i.ProductId == line.Product.ProductId);
            if (item is not null)
            {
                // Existing line: keeps its locked UnitPrice, only the quantity can change.
                var alreadyReceived = received.GetValueOrDefault(item.ProductId);
                if (line.Quantity < alreadyReceived)
                    return ServiceResult.Conflict(
                        $"{alreadyReceived} unit(s) of '{line.Product.ProductName}' were already received on this order; the quantity can't be lower."
                    );

                if (item.QuantityOrdered != line.Quantity)
                {
                    item.QuantityOrdered = line.Quantity;
                    item.TotalPrice = line.Quantity * item.UnitPrice;
                    changed = true;
                }
                keep.Add(item);
                continue;
            }

            // New line: must be orderable now, and takes the current price.
            var error = CheckOrderable(line, order.Supplier);
            if (error is not null)
                return ServiceResult.Conflict(error);

            var newItem = new PurchaseOrderItem
            {
                ProductId = line.Product.ProductId,
                QuantityOrdered = line.Quantity,
                UnitPrice = line.Offer!.SupplierPrice,
                TotalPrice = line.Quantity * line.Offer.SupplierPrice,
            };
            order.Items.Add(newItem);
            keep.Add(newItem);
            changed = true;
        }

        // Lines left out of the new list are removed from the order (deleted with the save).
        foreach (var removed in order.Items.Except(keep).ToList())
        {
            if (received.GetValueOrDefault(removed.ProductId) > 0)
                return ServiceResult.Conflict(
                    $"'{removed.Product.ProductName}' was already partly received on this order and can't be removed."
                );

            order.Items.Remove(removed);
            changed = true;
        }

        if (!changed)
            return ServiceResult.Ok($"No changes were made to purchase order {order.OrderNumber}.");

        var now = DateTime.Now;
        order.TotalAmount = order.Items.Sum(i => i.TotalPrice);
        order.UpdatedAt = now;

        try
        {
            await using var transaction = await _uow.BeginTransactionAsync();

            // Checked again in the database (and the order row locked until commit): the lines are only
            // saved if the order is STILL Ordered, so it can't be changed while it is being received or cancelled.
            if (
                !await _uow.PurchaseOrders.TryChangeStatusAsync(
                    purchaseOrderId,
                    PurchaseOrderStatuses.Ordered,
                    PurchaseOrderStatuses.Ordered,
                    now
                )
            )
                return ServiceResult.Conflict(
                    $"Purchase order {order.OrderNumber} was received or cancelled a moment ago. Please refresh the page."
                );

            // Items and the order's total are written by one SaveChanges, inside the same transaction.
            if (await TrySaveAsync(_uow, _logger) is { } saveError)
                return ServiceResult.Conflict(saveError);

            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Updating purchase order {PurchaseOrderId} failed.", purchaseOrderId);
            return ServiceResult.Conflict(
                "The changes could not be saved because of a database error. Please try again."
            );
        }

        _logger.LogInformation(
            "User {ActorId} updated purchase order {PurchaseOrderId}; it now has {ItemCount} item(s).",
            actorId,
            purchaseOrderId,
            order.Items.Count
        );
        return ServiceResult.Ok($"Purchase order {order.OrderNumber} was updated. New total: {order.TotalAmount:N2}.");
    }

    public async Task<ServiceResult> CancelPurchaseOrderAsync(int actorId, int purchaseOrderId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var order = await _uow.PurchaseOrders.GetByIdAsync(purchaseOrderId);
        if (order is null)
            return ServiceResult.NotFound($"Purchase order {purchaseOrderId} was not found.");
        if (order.Status != PurchaseOrderStatuses.Ordered)
            return ServiceResult.Conflict(
                $"Purchase order {order.OrderNumber} is {order.Status} and can't be cancelled."
            );

        // Checked again in the database: only cancels if the order is STILL Ordered.
        bool cancelled;
        try
        {
            cancelled = await _uow.PurchaseOrders.TryChangeStatusAsync(
                purchaseOrderId,
                PurchaseOrderStatuses.Ordered,
                PurchaseOrderStatuses.Cancelled,
                DateTime.Now
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Cancelling purchase order {PurchaseOrderId} failed.", purchaseOrderId);
            return ServiceResult.Conflict(
                "The order could not be cancelled because of a database error. Please try again."
            );
        }

        if (!cancelled)
            return ServiceResult.Conflict(
                $"Purchase order {order.OrderNumber} was received or cancelled a moment ago. Please refresh the page."
            );

        _logger.LogInformation("User {ActorId} cancelled purchase order {PurchaseOrderId}.", actorId, purchaseOrderId);
        return ServiceResult.Ok($"Purchase order {order.OrderNumber} was cancelled.");
    }

    public async Task<ServiceResult> ReceivePurchaseOrderAsync(int actorId, int purchaseOrderId)
    {
        var actor = await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var order = await _uow.PurchaseOrders.GetWithDetailsAsync(purchaseOrderId);
        if (order is null)
            return ServiceResult.NotFound($"Purchase order {purchaseOrderId} was not found.");
        if (order.Status != PurchaseOrderStatuses.Ordered)
            return ServiceResult.Conflict(
                $"Purchase order {order.OrderNumber} is {order.Status}; only Ordered orders can be received."
            );
        if (!order.Supplier.IsActive)
            return ServiceResult.Conflict(
                $"Supplier {order.Supplier.SupplierName} is inactive, so purchase order {order.OrderNumber} can't be received. Reactivate the supplier or cancel the order."
            );

        // What is still due on each line: everything, minus anything already received (older partial receipts).
        var received = await ReceivedByProductAsync(order.PurchaseOrderId);
        var due = order
            .Items.Select(item =>
                (Item: item, Quantity: item.QuantityOrdered - received.GetValueOrDefault(item.ProductId))
            )
            .ToList();

        var now = DateTime.Now;
        var unitsReceived = 0;
        try
        {
            // Everything below commits together or not at all: leaving this block without CommitAsync
            // (a failed check or an error) rolls every change back.
            await using var transaction = await _uow.BeginTransactionAsync();

            // 1. Status first, checked again in the database: only succeeds if the order is STILL Ordered.
            //    It also locks the order row until commit, so a second click waits and then finds it Fulfilled.
            if (
                !await _uow.PurchaseOrders.TryChangeStatusAsync(
                    purchaseOrderId,
                    PurchaseOrderStatuses.Ordered,
                    PurchaseOrderStatuses.Fulfilled,
                    now
                )
            )
                return ServiceResult.Conflict(
                    $"Purchase order {order.OrderNumber} was received or cancelled a moment ago. Please refresh the page."
                );

            // 2. Every line must still be an active offer from this supplier.
            var offerIds = new Dictionary<int, int>(); // ProductId -> ProductSupplierId
            foreach (var (item, _) in due)
            {
                var offer = await _uow.ProductSuppliers.GetOfferAsync(item.ProductId, order.SupplierId);
                if (offer is null || !offer.IsActive)
                    return ServiceResult.Conflict(
                        $"'{item.Product.ProductName}' is no longer an active product of {order.Supplier.SupplierName}. Nothing was received."
                    );
                offerIds[item.ProductId] = offer.ProductSupplierId;
            }

            // 3. Stock in, one line at a time, each with its StockIn transaction. The units are added to this
            //    supplier's stock of the product and to the product total.
            var stockIns = new List<InventoryTransaction>();
            foreach (var (item, quantity) in due.Where(d => d.Quantity > 0))
            {
                var offerId = offerIds[item.ProductId];
                await _uow.ProductSuppliers.IncreaseOfferStockAsync(offerId, quantity);
                var stockAfter = await _uow.Products.IncreaseStockAsync(item.ProductId, quantity, now);
                stockIns.Add(
                    new InventoryTransaction
                    {
                        ProductId = item.ProductId,
                        ProductSupplierId = offerId,
                        TransactionType = "StockIn",
                        Quantity = quantity,
                        PreviousQuantity = stockAfter - quantity,
                        PurchaseOrderId = order.PurchaseOrderId,
                        PurchaseRequestId = null,
                        Remarks = $"Received from {order.Supplier.SupplierName} on {order.OrderNumber}",
                        PerformedBy = actor.UserId,
                        TransactionDate = now,
                    }
                );
                unitsReceived += quantity;
            }

            await _uow.InventoryTransactions.AddRangeAsync(stockIns);
            if (await TrySaveAsync(_uow, _logger) is { } saveError)
                return ServiceResult.Conflict(saveError);

            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Receiving purchase order {PurchaseOrderId} failed.", purchaseOrderId);
            return ServiceResult.Conflict(
                "The order could not be received because of a database error. Nothing was changed. Please try again."
            );
        }

        _logger.LogInformation(
            "User {ActorId} received purchase order {PurchaseOrderId} ({Units} unit(s)).",
            actorId,
            purchaseOrderId,
            unitsReceived
        );
        return ServiceResult.Ok(
            $"Purchase order {order.OrderNumber} was received: {unitsReceived} unit(s) added to stock."
        );
    }

    // ================================================================ Queries

    public async Task<List<PurchaseOrderDto.ListItem>> GetPurchaseOrdersAsync(
        int actorId,
        string? status = null,
        int? supplierId = null,
        DateTime? from = null,
        DateTime? to = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var fromDate = from?.Date;
        var toEnd = to?.Date.AddDays(1).AddTicks(-1); // include the whole "to" day
        if (fromDate > toEnd)
            throw new ArgumentException("The start date must be on or before the end date.");

        var orders = await _uow.PurchaseOrders.GetAllWithSupplierAsync(
            CleanOptional(status),
            supplierId,
            fromDate,
            toEnd
        );
        return orders.Select(o => Fill(o, new PurchaseOrderDto.ListItem())).ToList();
    }

    public async Task<PagedResult<PurchaseOrderDto.ListItem>> GetPurchaseOrdersPageAsync(
        int actorId,
        PageQuery page,
        string? status = null,
        int? supplierId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var (fromDate, toEnd) = DateRange(from, to);
        var orders = await _uow.PurchaseOrders.GetPagedAsync(
            page,
            CleanOptional(status),
            supplierId,
            fromDate,
            toEnd,
            CleanOptional(search)
        );
        return orders.Map(o => Fill(o, new PurchaseOrderDto.ListItem()));
    }

    public async Task<PurchaseOrderDto.Details> GetPurchaseOrderByIdAsync(int actorId, int purchaseOrderId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var order =
            await _uow.PurchaseOrders.GetWithDetailsAsync(purchaseOrderId)
            ?? throw new KeyNotFoundException($"Purchase order {purchaseOrderId} was not found.");
        var received = await ReceivedByProductAsync(order.PurchaseOrderId);

        var details = Fill(order, new PurchaseOrderDto.Details());
        details.Items = order
            .Items.OrderBy(i => i.Product.ProductName)
            .Select(i => new PurchaseOrderDto.ItemDetails
            {
                OrderItemId = i.OrderItemId,
                ProductId = i.ProductId,
                ProductName = i.Product.ProductName,
                SKU = i.Product.SKU,
                QuantityOrdered = i.QuantityOrdered,
                QuantityReceived = received.GetValueOrDefault(i.ProductId),
                UnitPrice = i.UnitPrice,
                TotalPrice = i.TotalPrice,
            })
            .ToList();
        return details;
    }

    public async Task<List<PurchaseOrderDto.SupplierSuggestion>> GetReorderSuggestionsAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        // Same rule as StockService.GetReorderList: products whose total stock is below the product's
        // reorder level, listed under every active supplier that offers them.
        var offers = await _uow.ProductSuppliers.GetLowStockOffersAsync();
        return offers
            .GroupBy(ps => ps.SupplierId)
            .Select(g => new PurchaseOrderDto.SupplierSuggestion
            {
                SupplierId = g.Key,
                SupplierName = g.First().Supplier.SupplierName,
                Items = g.OrderBy(ps => ps.Product.ProductName)
                    .Select(ps => new PurchaseOrderDto.SuggestionItem
                    {
                        ProductSupplierId = ps.ProductSupplierId,
                        ProductId = ps.ProductId,
                        ProductName = ps.Product.ProductName,
                        SKU = ps.Product.SKU,
                        SupplierPrice = ps.SupplierPrice,
                        IsPreferred = ps.IsPreferred,
                        AvailableQuantity = ps.QuantityInStock,
                        ReorderLevel = ps.Product.ReorderLevel,
                        ProductAvailableQuantity = ps.Product.AvailableQuantity,
                    })
                    .ToList(),
            })
            .OrderBy(s => s.SupplierName)
            .ToList();
    }

    public async Task<List<PurchaseOrderDto.ReorderProduct>> GetReorderProductsAsync(int actorId, bool onlyLow = true)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        // Each product with every active offer, so any supplier of the product can be chosen when adding
        // it to the cart.
        var offers = onlyLow
            ? await _uow.ProductSuppliers.GetLowStockOffersAsync()
            : await _uow.ProductSuppliers.GetOrderableOffersAsync();
        return offers
            .GroupBy(ps => ps.ProductId)
            .Select(g =>
            {
                var product = g.First().Product;
                return new PurchaseOrderDto.ReorderProduct
                {
                    ProductId = product.ProductId,
                    ProductName = product.ProductName,
                    SKU = product.SKU,
                    AvailableQuantity = product.AvailableQuantity,
                    ReorderLevel = product.ReorderLevel,
                    Offers = g.OrderByDescending(ps => ps.IsPreferred)
                        .ThenBy(ps => ps.SupplierPrice)
                        .Select(ps => new PurchaseOrderDto.ReorderOffer
                        {
                            ProductSupplierId = ps.ProductSupplierId,
                            SupplierId = ps.SupplierId,
                            SupplierName = ps.Supplier.SupplierName,
                            SupplierPrice = ps.SupplierPrice,
                            IsPreferred = ps.IsPreferred,
                            QuantityInStock = ps.QuantityInStock,
                        })
                        .ToList(),
                };
            })
            .OrderBy(p => p.ProductName)
            .ToList();
    }

    // ================================================================ Helpers

    // Each posted line with its product and the supplier's offer for it.
    // Checks: at least one line, quantity above 0, no product listed twice, every product exists.
    private async Task<(List<Line> Lines, string? Error)> LoadLinesAsync(
        Supplier supplier,
        List<PurchaseOrderDto.ItemInput>? items
    )
    {
        var lines = new List<Line>();

        if (items is null || items.Count == 0)
            return (lines, "An order must have at least one item.");

        if (items.Select(i => i.ProductId).Distinct().Count() != items.Count)
            return (lines, "A product can appear only once in an order. Combine its quantities into one line.");

        foreach (var input in items)
        {
            if (input.QuantityOrdered <= 0)
                return (lines, "Each item's quantity must be greater than 0.");

            var product = await _uow.Products.GetByIdAsync(input.ProductId);
            if (product is null)
                return (lines, $"Product {input.ProductId} was not found.");

            var offer = await _uow.ProductSuppliers.GetOfferAsync(product.ProductId, supplier.SupplierId);
            lines.Add(new Line(product, offer, input.QuantityOrdered));
        }

        return (lines, null);
    }

    // A new line needs an active product that this supplier actively offers.
    private static string? CheckOrderable(Line line, Supplier supplier)
    {
        if (!line.Product.IsActive)
            return $"'{line.Product.ProductName}' is inactive and can't be ordered.";
        if (line.Offer is null || !line.Offer.IsActive)
            return $"{supplier.SupplierName} doesn't supply '{line.Product.ProductName}'. Add the product to this supplier first.";
        return null;
    }

    // Units already received on this order per product, from its StockIn transactions.
    private async Task<Dictionary<int, int>> ReceivedByProductAsync(int purchaseOrderId) =>
        (await _uow.InventoryTransactions.GetByPurchaseOrderAsync(purchaseOrderId))
            .Where(t => t.TransactionType == "StockIn")
            .GroupBy(t => t.ProductId)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Quantity));

    // "PO-2026-0001", "PO-2026-0002", ... per year.
    private async Task<string> NextOrderNumberAsync(int year)
    {
        var prefix = $"PO-{year}-";
        var latest = await _uow.PurchaseOrders.GetLatestOrderNumberAsync(prefix);
        var next = latest is not null && int.TryParse(latest[prefix.Length..], out var n) ? n + 1 : 1;
        return $"{prefix}{next:D4}";
    }

    private static T Fill<T>(PurchaseOrder o, T item)
        where T : PurchaseOrderDto.ListItem
    {
        item.PurchaseOrderId = o.PurchaseOrderId;
        item.OrderNumber = o.OrderNumber;
        item.SupplierId = o.SupplierId;
        item.SupplierName = o.Supplier?.SupplierName ?? string.Empty;
        item.Status = o.Status;
        item.TotalAmount = o.TotalAmount;
        item.CreatedByName = o.CreatedByUser?.FullName ?? string.Empty;
        item.CreatedAt = o.CreatedAt;
        item.UpdatedAt = o.UpdatedAt;
        return item;
    }
}
