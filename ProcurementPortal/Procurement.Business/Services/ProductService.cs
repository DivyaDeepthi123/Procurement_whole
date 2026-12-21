using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using static Procurement.Business.Services.ServiceHelpers;

namespace Procurement.Business.Services;

public class ProductService : IProductService
{
    private const int NameMaxLength = 150;
    private const int SkuMaxLength = 50;

    private readonly IUnitOfWork _uow;
    private readonly ILogger<ProductService> _logger;

    public ProductService(IUnitOfWork uow, ILogger<ProductService> logger)
    {
        _uow = uow;
        _logger = logger;
    }

    // ================================================================ Products

    public async Task<ServiceResult<int>> CreateProductAsync(int actorId, ProductDto.Create dto)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var name = CleanText(dto.ProductName);
        var sku = CleanText(dto.SKU);
        var check = await CheckProductAsync(
            name,
            sku,
            dto.CategoryId,
            excludeProductId: null,
            requireActiveCategory: true
        );
        if (check is not null)
            return ServiceResult<int>.From(check);

        if (dto.ReorderLevel < 0)
            return ServiceResult<int>.Fail("Reorder level can't be negative.");

        var offers = dto.Suppliers ?? new List<ProductDto.SupplierOffer>();
        if (offers.Select(o => o.SupplierId).Distinct().Count() != offers.Count)
            return ServiceResult<int>.Fail("Each supplier can be added only once to a product.");
        if (offers.Count(o => o.IsPreferred) > 1)
            return ServiceResult<int>.Fail("Only one supplier can be the preferred supplier.");

        foreach (var offer in offers)
        {
            var offerError = await CheckOfferAsync(offer);
            if (offerError is not null)
                return ServiceResult<int>.Fail(offerError);
        }

        var now = DateTime.Now;
        var product = new Product
        {
            ProductName = name,
            SKU = sku,
            CategoryId = dto.CategoryId,
            AvailableQuantity = 0,
            ReorderLevel = dto.ReorderLevel,
            IsActive = true,
            CreatedAt = now,
        };
        foreach (var offer in offers)
        {
            product.ProductSuppliers.Add(
                new ProductSupplier
                {
                    SupplierId = offer.SupplierId,
                    SupplierPrice = offer.SupplierPrice,
                    IsPreferred = offer.IsPreferred,
                    QuantityInStock = 0,
                    ReorderLevel = offer.ReorderLevel,
                    IsActive = true,
                    CreatedAt = now,
                }
            );
        }

        // The product and its supplier offers are written by one SaveChanges: one database transaction.
        await _uow.Products.AddAsync(product);
        if (await TrySaveAsync(_uow, _logger) is { } saveError)
            return ServiceResult<int>.Conflict(saveError);

        _logger.LogInformation(
            "User {ActorId} created product {ProductId} with {OfferCount} supplier offer(s).",
            actorId,
            product.ProductId,
            offers.Count
        );
        return ServiceResult<int>.Ok(product.ProductId, $"Product '{product.ProductName}' was created.");
    }

    public async Task<ServiceResult> UpdateProductAsync(int actorId, int productId, ProductDto.Update dto)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var product = await _uow.Products.GetByIdAsync(productId);
        if (product is null)
            return ServiceResult.NotFound($"Product {productId} was not found.");

        var name = CleanText(dto.ProductName);
        var sku = CleanText(dto.SKU);
        // Moving a product to another category needs that category to be active; keeping an inactive one is fine.
        var check = await CheckProductAsync(
            name,
            sku,
            dto.CategoryId,
            excludeProductId: productId,
            requireActiveCategory: product.CategoryId != dto.CategoryId
        );
        if (check is not null)
            return check;

        if (dto.ReorderLevel < 0)
            return ServiceResult.Fail("Reorder level can't be negative.");

        // The descriptive columns and the product-wide reorder level. Id, CreatedAt, IsActive and stock are locked.
        var changed = new List<string>();
        if (product.ProductName != name)
        {
            product.ProductName = name;
            changed.Add(nameof(Product.ProductName));
        }
        if (product.SKU != sku)
        {
            product.SKU = sku;
            changed.Add(nameof(Product.SKU));
        }
        if (product.CategoryId != dto.CategoryId)
        {
            product.CategoryId = dto.CategoryId;
            changed.Add(nameof(Product.CategoryId));
        }

        if (dto.ReorderLevel.HasValue && product.ReorderLevel != dto.ReorderLevel.Value)
        {
            product.ReorderLevel = dto.ReorderLevel.Value;
            changed.Add(nameof(Product.ReorderLevel));
        }

        if (changed.Count == 0)
            return ServiceResult.Ok($"No changes were made to '{product.ProductName}'.");

        product.UpdatedAt = DateTime.Now;
        if (await TrySaveAsync(_uow, _logger) is { } saveError2)
            return ServiceResult.Conflict(saveError2);

        // Field names only, never the values.
        _logger.LogInformation(
            "User {ActorId} updated product {ProductId}. Changed fields: {Fields}.",
            actorId,
            productId,
            string.Join(", ", changed)
        );
        return ServiceResult.Ok($"Product '{product.ProductName}' was updated.");
    }

    public Task<ServiceResult> DeactivateProductAsync(int actorId, int productId) =>
        SetProductActiveAsync(actorId, productId, active: false);

    public Task<ServiceResult> ReactivateProductAsync(int actorId, int productId) =>
        SetProductActiveAsync(actorId, productId, active: true);

    public async Task<List<ProductDto.ListItem>> GetProductsAsync(
        int actorId,
        string? search = null,
        bool? isActive = null
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        IEnumerable<Product> products = await _uow.Products.GetAllWithCategoryAsync(search);
        if (isActive.HasValue)
            products = products.Where(p => p.IsActive == isActive.Value);

        return products.Select(p => ToListItem(p, new ProductDto.ListItem())).ToList();
    }

    public async Task<PagedResult<ProductDto.ListItem>> GetProductsPageAsync(
        int actorId,
        PageQuery page,
        string? search = null,
        bool? isActive = null,
        int? categoryId = null,
        bool lowStockOnly = false
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var products = await _uow.Products.GetPagedAsync(
            page,
            CleanOptional(search),
            categoryId,
            isActive,
            lowStockOnly
        );
        return products.Map(p => ToListItem(p, new ProductDto.ListItem()));
    }

    public async Task<ProductDto.Details> GetProductByIdAsync(int actorId, int productId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var product =
            await _uow.Products.GetWithDetailsAsync(productId)
            ?? throw new KeyNotFoundException($"Product {productId} was not found.");

        var details = ToListItem(product, new ProductDto.Details());
        details.CategoryId = product.CategoryId;
        details.CreatedAt = product.CreatedAt;
        details.UpdatedAt = product.UpdatedAt;
        details.Suppliers = product
            .ProductSuppliers.OrderByDescending(ps => ps.IsActive)
            .ThenByDescending(ps => ps.IsPreferred)
            .ThenBy(ps => ps.SupplierPrice)
            .Select(ps => new ProductDto.OfferItem
            {
                ProductSupplierId = ps.ProductSupplierId,
                SupplierId = ps.SupplierId,
                SupplierName = ps.Supplier.SupplierName,
                SupplierIsActive = ps.Supplier.IsActive,
                SupplierPrice = ps.SupplierPrice,
                IsPreferred = ps.IsPreferred,
                IsActive = ps.IsActive,
                QuantityInStock = ps.QuantityInStock,
                ReorderLevel = ps.ReorderLevel,
            })
            .ToList();
        return details;
    }

    // ================================================================ Supplier offers

    public async Task<ServiceResult<int>> AddSupplierToProductAsync(
        int actorId,
        int productId,
        ProductDto.SupplierOffer dto
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var product = await _uow.Products.GetByIdAsync(productId);
        if (product is null)
            return ServiceResult<int>.NotFound($"Product {productId} was not found.");

        var error = await CheckOfferAsync(dto);
        if (error is not null)
            return ServiceResult<int>.Fail(error);

        // (ProductId, SupplierId) is unique, so an earlier, deactivated offer is reactivated instead.
        var offer = await _uow.ProductSuppliers.GetOfferAsync(productId, dto.SupplierId);
        if (offer is { IsActive: true })
            return ServiceResult<int>.Conflict(
                "This supplier already supplies this product. Update its price instead."
            );

        // Clearing the old preferred offer and saving the new one are two saves (only one preferred
        // offer per product is allowed at any moment), so they run in one transaction.
        await using var transaction = await _uow.BeginTransactionAsync();

        if (dto.IsPreferred)
        {
            var others = await _uow.ProductSuppliers.GetPreferredOffersToClearAsync(productId, dto.SupplierId);
            foreach (var other in others)
                other.IsPreferred = false;
            if (await TrySaveAsync(_uow, _logger) is { } saveError3)
                return ServiceResult<int>.Conflict(saveError3);
        }

        if (offer is null)
        {
            offer = new ProductSupplier
            {
                ProductId = productId,
                SupplierId = dto.SupplierId,
                SupplierPrice = dto.SupplierPrice,
                IsPreferred = dto.IsPreferred,
                QuantityInStock = 0,
                ReorderLevel = dto.ReorderLevel,
                IsActive = true,
                CreatedAt = DateTime.Now,
            };
            await _uow.ProductSuppliers.AddAsync(offer);
        }
        else
        {
            // A reactivated offer keeps the stock it still has.
            offer.SupplierPrice = dto.SupplierPrice;
            offer.IsPreferred = dto.IsPreferred;
            offer.ReorderLevel = dto.ReorderLevel;
            offer.IsActive = true;
        }

        if (await TrySaveAsync(_uow, _logger) is { } saveError4)
            return ServiceResult<int>.Conflict(saveError4);
        await transaction.CommitAsync();

        _logger.LogInformation(
            "User {ActorId} added supplier {SupplierId} to product {ProductId} (offer {ProductSupplierId}).",
            actorId,
            dto.SupplierId,
            productId,
            offer.ProductSupplierId
        );
        return ServiceResult<int>.Ok(offer.ProductSupplierId, $"Supplier was added to '{product.ProductName}'.");
    }

    public async Task<ServiceResult> UpdatePriceAndReorderLevelAsync(
        int actorId,
        int productSupplierId,
        ProductDto.PriceAndReorder dto
    )
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        if (dto.SupplierPrice <= 0)
            return ServiceResult.Fail("Price must be greater than 0.");
        if (dto.ReorderLevel < 0)
            return ServiceResult.Fail("Reorder level can't be negative.");

        var offer = await _uow.ProductSuppliers.GetWithDetailsAsync(productSupplierId);
        if (offer is null)
            return ServiceResult.NotFound($"Supplier offer {productSupplierId} was not found.");

        var changed = new List<string>();
        if (offer.SupplierPrice != dto.SupplierPrice)
        {
            offer.SupplierPrice = dto.SupplierPrice;
            changed.Add(nameof(ProductSupplier.SupplierPrice));
        }
        if (offer.ReorderLevel != dto.ReorderLevel)
        {
            // This supplier's own reorder level (the product-wide one is changed with UpdateProduct).
            offer.ReorderLevel = dto.ReorderLevel;
            changed.Add(nameof(ProductSupplier.ReorderLevel));
        }

        if (changed.Count == 0)
            return ServiceResult.Ok("No changes were made.");

        if (await TrySaveAsync(_uow, _logger) is { } saveError5)
            return ServiceResult.Conflict(saveError5);

        _logger.LogInformation(
            "User {ActorId} updated supplier offer {ProductSupplierId} (product {ProductId}). Changed fields: {Fields}.",
            actorId,
            productSupplierId,
            offer.ProductId,
            string.Join(", ", changed)
        );
        return ServiceResult.Ok(
            $"Price and reorder level were updated for '{offer.Product.ProductName}' from '{offer.Supplier.SupplierName}'."
        );
    }

    public async Task<ServiceResult> DeactivateProductSupplierAsync(int actorId, int productSupplierId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var offer = await _uow.ProductSuppliers.GetWithDetailsAsync(productSupplierId);
        if (offer is null)
            return ServiceResult.NotFound($"Supplier offer {productSupplierId} was not found.");

        var label = $"'{offer.Supplier.SupplierName}' for '{offer.Product.ProductName}'";
        if (!offer.IsActive)
            return ServiceResult.Ok($"The offer from {label} is already inactive.");

        // An inactive offer can't stay the preferred one.
        offer.IsActive = false;
        offer.IsPreferred = false;
        if (await TrySaveAsync(_uow, _logger) is { } saveError6)
            return ServiceResult.Conflict(saveError6);

        _logger.LogInformation(
            "User {ActorId} deactivated supplier offer {ProductSupplierId}.",
            actorId,
            productSupplierId
        );
        return ServiceResult.Ok(
            offer.QuantityInStock > 0
                ? $"The offer from {label} was deactivated. Its {offer.QuantityInStock} unit(s) in stock stay recorded but can't be requested until it is added again."
                : $"The offer from {label} was deactivated."
        );
    }

    public async Task<ServiceResult> SetPreferredSupplierAsync(int actorId, int productSupplierId)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var offer = await _uow.ProductSuppliers.GetWithDetailsAsync(productSupplierId);
        if (offer is null)
            return ServiceResult.NotFound($"Supplier offer {productSupplierId} was not found.");

        var label = $"'{offer.Supplier.SupplierName}'";
        if (!offer.IsActive)
            return ServiceResult.Conflict($"The offer from {label} is inactive and can't be the preferred supplier.");
        if (!offer.Supplier.IsActive)
            return ServiceResult.Conflict($"Supplier {label} is inactive and can't be the preferred supplier.");
        if (offer.IsPreferred)
            return ServiceResult.Ok($"{label} is already the preferred supplier of '{offer.Product.ProductName}'.");

        try
        {
            // Only one preferred offer per product is allowed at any moment (unique filtered index), so the
            // old one is cleared and saved first; both saves commit together or not at all.
            await using var transaction = await _uow.BeginTransactionAsync();

            var others = await _uow.ProductSuppliers.GetPreferredOffersToClearAsync(offer.ProductId, offer.SupplierId);
            if (others.Count > 0)
            {
                foreach (var other in others)
                    other.IsPreferred = false;
                if (await TrySaveAsync(_uow, _logger) is { } clearError)
                    return ServiceResult.Conflict(clearError);
            }

            offer.IsPreferred = true;
            if (await TrySaveAsync(_uow, _logger) is { } saveError)
                return ServiceResult.Conflict(saveError);

            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Setting offer {ProductSupplierId} as preferred failed.", productSupplierId);
            return ServiceResult.Conflict(
                "The preferred supplier could not be changed because of a database error. Please try again."
            );
        }

        _logger.LogInformation(
            "User {ActorId} set supplier offer {ProductSupplierId} as preferred for product {ProductId}.",
            actorId,
            productSupplierId,
            offer.ProductId
        );
        return ServiceResult.Ok($"{label} is now the preferred supplier of '{offer.Product.ProductName}'.");
    }

    // ================================================================ Catalog (any logged-in user)

    public async Task<List<ProductDto.CatalogItem>> GetEmployeeCatalogAsync(int actorId)
    {
        await RequireActorAsync(_uow, actorId);

        var offers = await _uow.ProductSuppliers.GetActiveWithDetailsAsync();
        return offers
            .Select(ps => new ProductDto.CatalogItem
            {
                ProductSupplierId = ps.ProductSupplierId,
                ProductId = ps.ProductId,
                ProductName = ps.Product.ProductName,
                SKU = ps.Product.SKU,
                CategoryName = ps.Product.Category.CategoryName,
                SupplierId = ps.SupplierId,
                SupplierName = ps.Supplier.SupplierName,
                SupplierPrice = ps.SupplierPrice,
                IsPreferred = ps.IsPreferred,
                InStock = ps.QuantityInStock > 0, // this supplier's stock; never the number itself
            })
            .ToList();
    }

    // ================================================================ Helpers

    private async Task<ServiceResult> SetProductActiveAsync(int actorId, int productId, bool active)
    {
        await RequireActorAsync(_uow, actorId, "InventoryAdmin");

        var product = await _uow.Products.GetByIdAsync(productId);
        if (product is null)
            return ServiceResult.NotFound($"Product {productId} was not found.");

        if (product.IsActive == active)
            return ServiceResult.Ok($"'{product.ProductName}' is already {(active ? "active" : "inactive")}.");

        product.IsActive = active;
        product.UpdatedAt = DateTime.Now;
        if (await TrySaveAsync(_uow, _logger) is { } saveError7)
            return ServiceResult.Conflict(saveError7);

        _logger.LogInformation(
            "User {ActorId} {Action} product {ProductId}.",
            actorId,
            active ? "reactivated" : "deactivated",
            productId
        );
        return ServiceResult.Ok($"'{product.ProductName}' was {(active ? "reactivated" : "deactivated")}.");
    }

    // Name and SKU (already cleaned) and category. Name and SKU must not match another product,
    // ignoring capital letters and extra spaces; the product being edited is left out of the check.
    // Returns null when everything is fine; a clash is a Conflict, anything else a validation failure.
    private async Task<ServiceResult?> CheckProductAsync(
        string name,
        string sku,
        int categoryId,
        int? excludeProductId,
        bool requireActiveCategory
    )
    {
        var error =
            CheckRequired(name, "Product name", NameMaxLength) ?? CheckRequired(sku, "Product code", SkuMaxLength);
        if (error is not null)
            return ServiceResult.Fail(error);

        var category = await _uow.Categories.GetByIdAsync(categoryId);
        if (category is null)
            return ServiceResult.Fail($"Category {categoryId} does not exist.");
        if (requireActiveCategory && !category.IsActive)
            return ServiceResult.Fail($"Category '{category.CategoryName}' is inactive. Choose an active category.");

        // Compared in memory: the stored values may differ only in case or spacing.
        var excludeId = excludeProductId ?? 0;
        var others = await _uow.Products.FindAsync(p => p.ProductId != excludeId);

        var nameKey = Key(name);
        if (others.Any(p => Key(p.ProductName) == nameKey))
            return ServiceResult.Conflict($"Another product is already named '{name}'.");

        var skuKey = Key(sku);
        if (others.Any(p => Key(p.SKU) == skuKey))
            return ServiceResult.Conflict($"Product code '{sku}' is already used by another product.");

        return null;
    }

    private async Task<string?> CheckOfferAsync(ProductDto.SupplierOffer offer)
    {
        if (offer.SupplierPrice <= 0)
            return "Supplier price must be greater than 0.";
        if (offer.ReorderLevel < 0)
            return "Reorder level can't be negative.";

        var supplier = await _uow.Suppliers.GetByIdAsync(offer.SupplierId);
        if (supplier is null)
            return $"Supplier {offer.SupplierId} was not found.";
        if (!supplier.IsActive)
            return $"Supplier '{supplier.SupplierName}' is inactive.";

        return null;
    }

    private static T ToListItem<T>(Product p, T item)
        where T : ProductDto.ListItem
    {
        item.ProductId = p.ProductId;
        item.ProductName = p.ProductName;
        item.SKU = p.SKU;
        item.CategoryName = p.Category?.CategoryName ?? string.Empty;
        item.AvailableQuantity = p.AvailableQuantity;
        item.ReorderLevel = p.ReorderLevel;
        item.IsActive = p.IsActive;
        return item;
    }
}
