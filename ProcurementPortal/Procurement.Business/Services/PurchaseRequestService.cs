using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class PurchaseRequestService : IPurchaseRequestService
{
    private const int DescriptionMaxLength = 500;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<PurchaseRequestService> _logger;

    public PurchaseRequestService(IUnitOfWork uow, ILogger<PurchaseRequestService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    // ================================================================ Employee: actions

    public async Task<ServiceResult<int>> CreateRequestAsync(int actorId, PurchaseRequestDto.Create dto)
    {
        var employee = await RequireActorAsync(_uow, actorId, "Employee");

        // The request goes to the employee's manager, who must be an active Manager.
        var managerError = await CheckManagerAsync(employee);
        if (managerError is not null)
            return ServiceResult<int>.Conflict(managerError);

        if (dto.RequiredDate < DateOnly.FromDateTime(DateTime.Today))
            return ServiceResult<int>.Fail("Required date can't be in the past.");

        var description = CleanOptional(dto.Description);
        var descriptionError = CheckOptional(description, "Description", DescriptionMaxLength);
        if (descriptionError is not null)
            return ServiceResult<int>.Fail(descriptionError);

        var (offers, linesError) = await LoadOffersAsync(dto.Items);
        if (linesError is not null)
            return ServiceResult<int>.Fail(linesError);

        // Every line is new here: each offer must be orderable right now.
        foreach (var (offer, _) in offers)
        {
            var offerError = CheckOrderable(offer);
            if (offerError is not null)
                return ServiceResult<int>.Conflict(offerError);
        }

        var stockError = CheckStock(offers, previous: null);
        if (stockError is not null)
            return ServiceResult<int>.Conflict(stockError);

        var now = DateTime.Now;
        var request = new PurchaseRequest
        {
            RequestNumber = await NextRequestNumberAsync(now.Year),
            EmployeeId = employee.UserId,
            RequiredDate = dto.RequiredDate,
            Description = description,
            Status = "Pending",
            ApproverId = null, // set by the manager on approval (CK_PurchaseRequests_Approval)
            CreatedAt = now,
        };

        // The price is locked now: later changes to the supplier's price don't touch this request.
        foreach (var (offer, quantity) in offers)
        {
            request.Items.Add(
                new PurchaseRequestItem
                {
                    ProductId = offer.ProductId,
                    SupplierId = offer.SupplierId,
                    Quantity = quantity,
                    QuantityIssued = 0,
                    UnitPrice = offer.SupplierPrice,
                    TotalPrice = quantity * offer.SupplierPrice,
                }
            );
        }
        request.EstimatedTotal = request.Items.Sum(i => i.TotalPrice);

        // The request and its items are written by one SaveChanges: one database transaction.
        await _uow.PurchaseRequests.AddAsync(request);
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult<int>.Conflict(saveError);

        _logger.LogInformation(
            "Employee {ActorId} created purchase request {RequestId} ({RequestNumber}) with {ItemCount} item(s).",
            actorId,
            request.RequestId,
            request.RequestNumber,
            request.Items.Count
        );
        return ServiceResult<int>.Ok(
            request.RequestId,
            $"Request {request.RequestNumber} was submitted for approval. Total: {request.EstimatedTotal:N2}."
        );
    }

    public async Task<ServiceResult> UpdateRequestAsync(int actorId, int requestId, PurchaseRequestDto.Update dto)
    {
        await RequireActorAsync(_uow, actorId, "Employee");

        var (found, accessError) = await GetOwnPendingAsync(actorId, requestId, "changed");
        if (accessError is not null)
            return accessError;
        var request = found!;

        var changed = false;

        // Description: only when sent (null keeps it); an empty one removes it.
        if (dto.Description is not null)
        {
            var description = CleanOptional(dto.Description);
            var descriptionError = CheckOptional(description, "Description", DescriptionMaxLength);
            if (descriptionError is not null)
                return ServiceResult.Fail(descriptionError);
            if (description != request.Description)
            {
                request.Description = description;
                changed = true;
            }
        }

        var (offers, linesError) = await LoadOffersAsync(dto.Items);
        if (linesError is not null)
            return ServiceResult.Fail(linesError);

        // Stock is only checked where the request now asks for more from a supplier than before.
        var previous = request.Items.ToDictionary(i => i.ProductSupplier.ProductSupplierId, i => i.Quantity);

        var keep = new List<PurchaseRequestItem>();
        foreach (var (offer, quantity) in offers)
        {
            var item = request.Items.FirstOrDefault(i =>
                i.ProductId == offer.ProductId && i.SupplierId == offer.SupplierId
            );
            if (item is not null)
            {
                // Existing line: keeps its locked UnitPrice, only the quantity can change.
                if (item.Quantity != quantity)
                {
                    item.Quantity = quantity;
                    item.TotalPrice = quantity * item.UnitPrice;
                    changed = true;
                }
                keep.Add(item);
                continue;
            }

            // New line: must be orderable now, and takes the current price.
            var offerError = CheckOrderable(offer);
            if (offerError is not null)
                return ServiceResult.Conflict(offerError);

            var newItem = new PurchaseRequestItem
            {
                ProductId = offer.ProductId,
                SupplierId = offer.SupplierId,
                Quantity = quantity,
                QuantityIssued = 0,
                UnitPrice = offer.SupplierPrice,
                TotalPrice = quantity * offer.SupplierPrice,
            };
            request.Items.Add(newItem);
            keep.Add(newItem);
            changed = true;
        }

        var stockError = CheckStock(offers, previous);
        if (stockError is not null)
            return ServiceResult.Conflict(stockError);

        // Lines left out of the new list are removed from the request (deleted with the save).
        foreach (var removed in request.Items.Except(keep).ToList())
        {
            request.Items.Remove(removed);
            changed = true;
        }

        if (!changed)
            return ServiceResult.Ok($"No changes were made to request {request.RequestNumber}.");

        request.EstimatedTotal = request.Items.Sum(i => i.TotalPrice);
        request.UpdatedAt = DateTime.Now;

        // Items and the request's total are written by one SaveChanges: one database transaction.
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult.Conflict(saveError);

        _logger.LogInformation(
            "Employee {ActorId} updated purchase request {RequestId}; it now has {ItemCount} item(s).",
            actorId,
            requestId,
            request.Items.Count
        );
        return ServiceResult.Ok(
            $"Request {request.RequestNumber} was updated. New total: {request.EstimatedTotal:N2}."
        );
    }

    public async Task<ServiceResult> CancelRequestAsync(int actorId, int requestId)
    {
        await RequireActorAsync(_uow, actorId, "Employee");

        var (found, accessError) = await GetOwnPendingAsync(actorId, requestId, "cancelled");
        if (accessError is not null)
            return accessError;
        var request = found!;

        request.Status = "Cancelled";
        request.UpdatedAt = DateTime.Now;
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult.Conflict(saveError);

        _logger.LogInformation("Employee {ActorId} cancelled purchase request {RequestId}.", actorId, requestId);
        return ServiceResult.Ok($"Request {request.RequestNumber} was cancelled.");
    }

    // ================================================================ Employee: queries

    public async Task<List<PurchaseRequestDto.ListItem>> GetMyRequestsAsync(int actorId, string? status = null)
    {
        await RequireActorAsync(_uow, actorId, "Employee");

        var requests = await _uow.PurchaseRequests.GetByEmployeeAsync(actorId, CleanOptional(status));
        return requests.Select(PurchaseRequestMapper.ToListItem).ToList();
    }

    public async Task<PagedResult<PurchaseRequestDto.ListItem>> GetMyRequestsPageAsync(
        int actorId,
        PageQuery page,
        string? status = null,
        string? search = null
    )
    {
        await RequireActorAsync(_uow, actorId, "Employee");

        var requests = await _uow.PurchaseRequests.GetPagedAsync(
            page,
            employeeId: actorId,
            status: CleanOptional(status),
            search: CleanOptional(search)
        );
        return requests.Map(PurchaseRequestMapper.ToListItem);
    }

    public async Task<PurchaseRequestDto.Details> GetMyRequestByIdAsync(int actorId, int requestId)
    {
        await RequireActorAsync(_uow, actorId, "Employee");

        var request = await _uow.PurchaseRequests.GetWithDetailsAsync(requestId);

        // Someone else's request is reported exactly like a missing one.
        if (request is null || request.EmployeeId != actorId)
            throw new KeyNotFoundException($"Request {requestId} was not found.");

        return PurchaseRequestMapper.ToDetails(request);
    }

    // ================================================================ SystemAdmin: read only

    public async Task<List<PurchaseRequestDto.ListItem>> GetAllRequestsAsync(
        int actorId,
        string? status = null,
        int? employeeId = null,
        DateTime? from = null,
        DateTime? to = null
    )
    {
        await RequireActorAsync(_uow, actorId, "SystemAdmin");

        var fromDate = from?.Date;
        var toEnd = to?.Date.AddDays(1).AddTicks(-1); // include the whole "to" day
        if (fromDate > toEnd)
            throw new ArgumentException("The start date must be on or before the end date.");

        var requests = await _uow.PurchaseRequests.GetFilteredAsync(CleanOptional(status), employeeId, fromDate, toEnd);
        return requests.Select(PurchaseRequestMapper.ToListItem).ToList();
    }

    public async Task<PagedResult<PurchaseRequestDto.ListItem>> GetAllRequestsPageAsync(
        int actorId,
        PageQuery page,
        string? status = null,
        int? employeeId = null,
        DateTime? from = null,
        DateTime? to = null,
        string? search = null
    )
    {
        await RequireActorAsync(_uow, actorId, "SystemAdmin");

        var (fromDate, toEnd) = DateRange(from, to);
        var requests = await _uow.PurchaseRequests.GetPagedAsync(
            page,
            employeeId: employeeId,
            status: CleanOptional(status),
            from: fromDate,
            to: toEnd,
            search: CleanOptional(search)
        );
        return requests.Map(PurchaseRequestMapper.ToListItem);
    }

    // ================================================================ Helpers

    private async Task<string?> CheckManagerAsync(User employee)
    {
        var manager = employee.ManagerId is null
            ? null
            : await _uow.Users.GetWithDetailsAsync(employee.ManagerId.Value);
        if (manager is null || !manager.IsActive || manager.Role.RoleName != "Manager")
            return "You don't have an active manager to approve your request. Please contact the system administrator.";
        return null;
    }

    // The actor's own request, tracked with its items, and only while Pending.
    // Someone else's request gets the same "not found" message as a missing one.
    private async Task<(PurchaseRequest? Request, ServiceResult? Failure)> GetOwnPendingAsync(
        int actorId,
        int requestId,
        string action
    )
    {
        var request = await _uow.PurchaseRequests.GetWithDetailsAsync(requestId);
        if (request is null || request.EmployeeId != actorId)
            return (null, ServiceResult.NotFound($"Request {requestId} was not found."));

        if (request.Status != "Pending")
            return (
                null,
                ServiceResult.Conflict(
                    $"Request {request.RequestNumber} is {request.Status} and can no longer be {action}."
                )
            );

        return (request, null);
    }

    // Each line's supplier offer (tracked, with Product and Supplier).
    // Checks: at least one line, quantity above 0, no offer listed twice, every offer exists.
    private async Task<(List<(ProductSupplier Offer, int Quantity)> Offers, string? Error)> LoadOffersAsync(
        List<PurchaseRequestDto.ItemInput>? lines
    )
    {
        var result = new List<(ProductSupplier Offer, int Quantity)>();

        if (lines is null || lines.Count == 0)
            return (result, "A request must have at least one item.");

        if (lines.Select(l => l.ProductSupplierId).Distinct().Count() != lines.Count)
            return (
                result,
                "The same product from the same supplier is listed more than once. Combine them into one line."
            );

        foreach (var line in lines)
        {
            if (line.Quantity <= 0)
                return (result, "Each item's quantity must be greater than 0.");

            var offer = await _uow.ProductSuppliers.GetWithDetailsAsync(line.ProductSupplierId);
            if (offer is null)
                return (result, $"Item {line.ProductSupplierId} was not found in the catalog.");

            result.Add((offer, line.Quantity));
        }

        return (result, null);
    }

    // A new line can only use an active offer whose product and supplier are both active.
    private static string? CheckOrderable(ProductSupplier offer)
    {
        if (!offer.Product.IsActive)
            return $"'{offer.Product.ProductName}' is no longer available.";
        if (!offer.Supplier.IsActive || !offer.IsActive)
            return $"'{offer.Product.ProductName}' from '{offer.Supplier.SupplierName}' is no longer available.";
        return null;
    }

    // Stock is kept per supplier offer: each line is checked against the stock bought from its supplier
    // (ProductSuppliers.QuantityInStock), which is also the stock a delivery takes it from.
    // previous = quantity per offer already on the request (update); null for a new request.
    // The message never shows the stock number (employees only ever see in stock / out of stock).
    private static string? CheckStock(
        IEnumerable<(ProductSupplier Offer, int Quantity)> lines,
        Dictionary<int, int>? previous
    )
    {
        foreach (var (offer, requested) in lines)
        {
            var before = previous?.GetValueOrDefault(offer.ProductSupplierId) ?? 0;
            if (requested <= before)
                continue;

            var label = $"'{offer.Product.ProductName}' from '{offer.Supplier.SupplierName}'";
            if (requested > offer.QuantityInStock)
                return offer.QuantityInStock <= 0
                    ? $"{label} is out of stock."
                    : $"There isn't enough stock of {label} for {requested} unit(s). Please lower the quantity or choose another supplier.";
        }
        return null;
    }

    // "PR-2026-0001", "PR-2026-0002", ... per year. The number column is unique: if two requests are
    // saved at the same moment, the second save fails with a readable message and can be retried.
    private async Task<string> NextRequestNumberAsync(int year)
    {
        var prefix = $"PR-{year}-";
        var latest = await _uow.PurchaseRequests.GetLatestRequestNumberAsync(prefix);
        var next = latest is not null && int.TryParse(latest[prefix.Length..], out var n) ? n + 1 : 1;
        return $"{prefix}{next:D4}";
    }
}
