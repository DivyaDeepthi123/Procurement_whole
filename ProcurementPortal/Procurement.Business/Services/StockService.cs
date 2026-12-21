using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

// Read-only stock views. Stock changes only through purchase orders (Fulfilled = StockIn, see
// PurchaseOrderService.ReceivePurchaseOrderAsync) and approvals (Approved = StockOut, see ApprovalService).
public class StockService : IStockService
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<StockService> _logger;

    public StockService(IUnitOfWork uow, ILogger<StockService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    public async Task<List<StockDto.ReorderItem>> GetReorderListAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        // Active offers (active product and supplier) whose own stock is below their own reorder level.
        var offers = await _uow.ProductSuppliers.GetLowStockOffersAsync();
        return offers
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
                AvailableQuantity = ps.QuantityInStock,
                ReorderLevel = ps.ReorderLevel,
                ProductAvailableQuantity = ps.Product.AvailableQuantity,
            })
            .ToList();
    }

    public async Task<List<StockDto.TransactionItem>> GetTransactionsAsync(
        int actorId,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var (fromDate, toEnd) = DateRange(from, to);
        var transactions = await _uow.InventoryTransactions.GetFilteredAsync(
            from: fromDate,
            to: toEnd,
            productId: productId
        );
        return transactions.Select(ToTransactionItem).ToList();
    }

    public async Task<PagedResult<StockDto.TransactionItem>> GetTransactionsPageAsync(
        int actorId,
        PageQuery page,
        DateTime? from = null,
        DateTime? to = null,
        int? productId = null,
        string? type = null,
        string? search = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var (fromDate, toEnd) = DateRange(from, to);
        var transactions = await _uow.InventoryTransactions.GetPagedAsync(
            page,
            CleanOptional(type),
            fromDate,
            toEnd,
            productId,
            CleanOptional(search)
        );
        return transactions.Map(ToTransactionItem);
    }

    // ================================================================ Helpers

    private static StockDto.TransactionItem ToTransactionItem(InventoryTransaction t) =>
        new()
        {
            TransactionId = t.TransactionId,
            TransactionDate = t.TransactionDate,
            ProductId = t.ProductId,
            ProductName = t.Product.ProductName,
            ProductSupplierId = t.ProductSupplierId,
            SupplierName = t.ProductSupplier?.Supplier?.SupplierName,
            TransactionType = t.TransactionType,
            Quantity = t.Quantity,
            PreviousQuantity = t.PreviousQuantity,
            NewQuantity =
                t.TransactionType == "StockIn" ? t.PreviousQuantity + t.Quantity : t.PreviousQuantity - t.Quantity,
            PurchaseOrderId = t.PurchaseOrderId,
            PurchaseRequestId = t.PurchaseRequestId,
            Remarks = t.Remarks,
            PerformedByName = t.PerformedByUser.FullName,
        };
}
