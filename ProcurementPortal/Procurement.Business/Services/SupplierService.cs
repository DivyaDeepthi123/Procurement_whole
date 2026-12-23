using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class SupplierService : ISupplierService
{
    private const int NameMaxLength = 150;
    private const int ContactMaxLength = 100;
    private const int EmailMaxLength = 150;
    private const int PhoneMaxLength = 20;
    private const int AddressMaxLength = 300;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<SupplierService> _logger;

    public SupplierService(IUnitOfWork uow, ILogger<SupplierService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    // Cleaned descriptive columns of a supplier, shared by create and update.
    private sealed record SupplierFields(
        string Name,
        string? ContactPerson,
        string? Email,
        string? Phone,
        string? Address
    );

    public async Task<ServiceResult<int>> CreateSupplierAsync(int actorId, SupplierDto.Create dto)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var fields = Clean(dto.SupplierName, dto.ContactPerson, dto.Email, dto.Phone, dto.Address);
        var check = await CheckSupplierAsync(fields, excludeSupplierId: null);
        if (check is not null)
            return ServiceResult<int>.From(check);

        var supplier = new Supplier
        {
            SupplierName = fields.Name,
            ContactPerson = fields.ContactPerson,
            Email = fields.Email,
            Phone = fields.Phone,
            Address = fields.Address,
            IsActive = true,
            CreatedAt = DateTime.Now,
        };
        await _uow.Suppliers.AddAsync(supplier);
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult<int>.Conflict(saveError);

        _logger.LogInformation("User {ActorId} created supplier {SupplierId}.", actorId, supplier.SupplierId);
        return ServiceResult<int>.Ok(supplier.SupplierId, $"Supplier '{supplier.SupplierName}' was created.");
    }

    public async Task<ServiceResult> UpdateSupplierAsync(int actorId, int supplierId, SupplierDto.Update dto)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var supplier = await _uow.Suppliers.GetByIdAsync(supplierId);
        if (supplier is null)
            return ServiceResult.NotFound($"Supplier {supplierId} was not found.");

        var fields = Clean(dto.SupplierName, dto.ContactPerson, dto.Email, dto.Phone, dto.Address);
        var check = await CheckSupplierAsync(fields, excludeSupplierId: supplierId);
        if (check is not null)
            return check;

        // Only the descriptive columns. SupplierId, CreatedAt and IsActive are locked.
        var changed = new List<string>();
        if (supplier.SupplierName != fields.Name)
        {
            supplier.SupplierName = fields.Name;
            changed.Add(nameof(Supplier.SupplierName));
        }
        if (supplier.ContactPerson != fields.ContactPerson)
        {
            supplier.ContactPerson = fields.ContactPerson;
            changed.Add(nameof(Supplier.ContactPerson));
        }
        if (supplier.Email != fields.Email)
        {
            supplier.Email = fields.Email;
            changed.Add(nameof(Supplier.Email));
        }
        if (supplier.Phone != fields.Phone)
        {
            supplier.Phone = fields.Phone;
            changed.Add(nameof(Supplier.Phone));
        }
        if (supplier.Address != fields.Address)
        {
            supplier.Address = fields.Address;
            changed.Add(nameof(Supplier.Address));
        }

        if (changed.Count == 0)
            return ServiceResult.Ok($"No changes were made to '{supplier.SupplierName}'.");

        // Suppliers has no UpdatedAt column, so there is no change date to set.
        if (await TrySaveAsync(_uow, _logger) is { } saveError2)
            return ServiceResult.Conflict(saveError2);

        _logger.LogInformation(
            "User {ActorId} updated supplier {SupplierId}. Changed fields: {Fields}.",
            actorId,
            supplierId,
            string.Join(", ", changed)
        );
        return ServiceResult.Ok($"Supplier '{supplier.SupplierName}' was updated.");
    }

    public Task<ServiceResult> DeactivateSupplierAsync(int actorId, int supplierId) =>
        SetActiveAsync(actorId, supplierId, active: false);

    public Task<ServiceResult> ReactivateSupplierAsync(int actorId, int supplierId) =>
        SetActiveAsync(actorId, supplierId, active: true);

    public async Task<PagedResult<SupplierDto.ListItem>> GetSuppliersPageAsync(
        int actorId,
        PageQuery page,
        string? search = null,
        bool? isActive = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var suppliers = await _uow.Suppliers.GetPagedAsync(page, CleanOptional(search), isActive);
        return suppliers.Map(s => ToListItem(s, new SupplierDto.ListItem()));
    }

    public async Task<List<SupplierDto.ListItem>> GetSuppliersAsync(
        int actorId,
        string? search = null,
        bool? isActive = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        IEnumerable<Supplier> suppliers = await _uow.Suppliers.GetAllAsync();

        if (isActive.HasValue)
            suppliers = suppliers.Where(s => s.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            suppliers = suppliers.Where(s =>
                s.SupplierName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (s.ContactPerson?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (s.Email?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
            );
        }

        return suppliers.Select(s => ToListItem(s, new SupplierDto.ListItem())).ToList();
    }

    public async Task<SupplierDto.Details> GetSupplierByIdAsync(int actorId, int supplierId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var supplier =
            await _uow.Suppliers.GetWithProductsAsync(supplierId)
            ?? throw new KeyNotFoundException($"Supplier {supplierId} was not found.");

        var details = ToListItem(supplier, new SupplierDto.Details());
        details.Address = supplier.Address;
        details.CreatedAt = supplier.CreatedAt;
        details.Products = supplier
            .ProductSuppliers.OrderByDescending(ps => ps.IsActive)
            .ThenBy(ps => ps.Product.ProductName)
            .Select(ps => new SupplierDto.ProductOffer
            {
                ProductSupplierId = ps.ProductSupplierId,
                ProductId = ps.ProductId,
                ProductName = ps.Product.ProductName,
                SKU = ps.Product.SKU,
                ProductIsActive = ps.Product.IsActive,
                SupplierPrice = ps.SupplierPrice,
                IsPreferred = ps.IsPreferred,
                IsActive = ps.IsActive,
                QuantityInStock = ps.QuantityInStock,
            })
            .ToList();
        return details;
    }

    // ================================================================ Helpers

    private async Task<ServiceResult> SetActiveAsync(int actorId, int supplierId, bool active)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var supplier = await _uow.Suppliers.GetByIdAsync(supplierId);
        if (supplier is null)
            return ServiceResult.NotFound($"Supplier {supplierId} was not found.");

        if (supplier.IsActive == active)
            return ServiceResult.Ok($"'{supplier.SupplierName}' is already {(active ? "active" : "inactive")}.");

        // Its offers stay as they are; the catalog hides offers from inactive suppliers.
        supplier.IsActive = active;

        // Deactivating also cancels the Pending requests with any item from this supplier; both commit together.
        await using var transaction = await _uow.BeginTransactionAsync();
        var cancelled = active ? 0 : await CancelPendingRequestsContainingAsync(_uow, null, supplierId, DateTime.Now);
        if (await TrySaveAsync(_uow, _logger) is { } saveError3)
            return ServiceResult.Conflict(saveError3);
        await transaction.CommitAsync();

        _logger.LogInformation(
            "User {ActorId} {Action} supplier {SupplierId}.",
            actorId,
            active ? "reactivated" : "deactivated",
            supplierId
        );
        return ServiceResult.Ok(
            $"'{supplier.SupplierName}' was {(active ? "reactivated" : "deactivated")}.{CancelledRequestsNote(cancelled)}"
        );
    }

    private static SupplierFields Clean(
        string? name,
        string? contactPerson,
        string? email,
        string? phone,
        string? address
    ) =>
        new(
            CleanText(name),
            CleanOptional(contactPerson),
            CleanOptional(email)?.ToLowerInvariant(),
            CleanOptional(phone),
            CleanOptional(address)
        );

    // Lengths, email format, and name not matching another supplier (ignoring capital letters and
    // extra spaces; the supplier being edited is left out of the check).
    // Returns null when everything is fine; a name clash is a Conflict, anything else a validation failure.
    private async Task<ServiceResult?> CheckSupplierAsync(SupplierFields f, int? excludeSupplierId)
    {
        var error =
            CheckRequired(f.Name, "Supplier name", NameMaxLength)
            ?? CheckOptional(f.ContactPerson, "Contact person", ContactMaxLength)
            ?? CheckOptional(f.Email, "Email", EmailMaxLength)
            ?? CheckOptional(f.Phone, "Phone", PhoneMaxLength)
            ?? CheckOptional(f.Address, "Address", AddressMaxLength);
        if (error is not null)
            return ServiceResult.Fail(error);

        if (f.Email is not null && !IsValidEmail(f.Email))
            return ServiceResult.Fail($"'{f.Email}' is not a valid email address.");

        var excludeId = excludeSupplierId ?? 0;
        var others = await _uow.Suppliers.FindAsync(s => s.SupplierId != excludeId);
        var nameKey = Key(f.Name);
        if (others.Any(s => Key(s.SupplierName) == nameKey))
            return ServiceResult.Conflict($"Another supplier is already named '{f.Name}'.");

        return null;
    }

    private static T ToListItem<T>(Supplier s, T item)
        where T : SupplierDto.ListItem
    {
        item.SupplierId = s.SupplierId;
        item.SupplierName = s.SupplierName;
        item.ContactPerson = s.ContactPerson;
        item.Email = s.Email;
        item.Phone = s.Phone;
        item.IsActive = s.IsActive;
        return item;
    }
}
