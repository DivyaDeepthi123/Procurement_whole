using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Procurement.Models.DTOs;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Inventory.Models;

// ==================================================================== Categories

public class CategoryListViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public PagedList<CategoryDto.ListItem> Categories { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
}

public class CategoryFormViewModel
{
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Category name is required.")]
    [MaxLength(100, ErrorMessage = "Category name can't be longer than 100 characters.")]
    [Display(Name = "Category name")]
    public string CategoryName { get; set; } = string.Empty;
}

// ==================================================================== Suppliers

public class SupplierListViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public PagedList<SupplierDto.ListItem> Suppliers { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Status);
}

public class SupplierFormViewModel
{
    public int? SupplierId { get; set; }

    [Required(ErrorMessage = "Supplier name is required.")]
    [MaxLength(150)]
    [Display(Name = "Supplier name")]
    public string SupplierName { get; set; } = string.Empty;

    [MaxLength(100)]
    [Display(Name = "Contact person")]
    public string? ContactPerson { get; set; }

    [MaxLength(150)]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string? Email { get; set; }

    [MaxLength(20)]
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    public string? Phone { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }
}

// ==================================================================== Products

public class ProductListViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public bool LowStockOnly { get; set; }
    public PagedList<ProductDto.ListItem> Products { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Status) || LowStockOnly;
}

public class SupplierOfferInput
{
    [Required(ErrorMessage = "Choose a supplier.")]
    [Display(Name = "Supplier")]
    public int? SupplierId { get; set; }

    [Required(ErrorMessage = "Enter the price.")]
    [Range(0.01, 99999999.99, ErrorMessage = "Price must be greater than 0.")]
    [Display(Name = "Price")]
    public decimal? SupplierPrice { get; set; }

    [Display(Name = "Preferred")]
    public bool IsPreferred { get; set; }
}

public class ProductFormViewModel : IValidatableObject
{
    public int? ProductId { get; set; }
    public bool IsEdit => ProductId.HasValue;

    [Required(ErrorMessage = "Product name is required.")]
    [MaxLength(150)]
    [Display(Name = "Product name")]
    public string ProductName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Product code (SKU) is required.")]
    [MaxLength(50)]
    [Display(Name = "Product code (SKU)")]
    public string SKU { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a category.")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    // Product-wide reorder level. On create it is also each supplier offer's starting reorder level.
    [Required(ErrorMessage = "Enter a reorder level.")]
    [Range(0, 1000000, ErrorMessage = "Reorder level must be 0 or more.")]
    [Display(Name = "Reorder level")]
    public int? ReorderLevel { get; set; } = 10;

    // Create only: the product's supplier offers.
    public List<SupplierOfferInput> Suppliers { get; set; } = new();

    public IEnumerable<SelectListItem> Categories { get; set; } = Enumerable.Empty<SelectListItem>();
    public List<SupplierDto.ListItem> SupplierOptions { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IsEdit)
            yield break;
        if (Suppliers.Count(s => s.IsPreferred) > 1)
            yield return new ValidationResult(
                "Only one supplier can be the preferred supplier.",
                new[] { nameof(Suppliers) }
            );
        if (Suppliers.Where(s => s.SupplierId.HasValue).GroupBy(s => s.SupplierId).Any(g => g.Count() > 1))
            yield return new ValidationResult(
                "Each supplier can be added only once to a product.",
                new[] { nameof(Suppliers) }
            );
    }
}

public class ProductDetailsViewModel
{
    public ProductDto.Details Product { get; set; } = null!;
    public List<StockDto.TransactionItem> RecentTransactions { get; set; } = new();
    public AddOfferViewModel AddOffer { get; set; } = new();
    public List<SupplierDto.ListItem> AvailableSuppliers { get; set; } = new();
}

public class AddOfferViewModel
{
    [Required(ErrorMessage = "Choose a supplier.")]
    [Display(Name = "Supplier")]
    public int? SupplierId { get; set; }

    [Required(ErrorMessage = "Enter the price.")]
    [Range(0.01, 99999999.99, ErrorMessage = "Price must be greater than 0.")]
    [Display(Name = "Price per unit")]
    public decimal? SupplierPrice { get; set; }

    [Display(Name = "Make this the preferred supplier")]
    public bool IsPreferred { get; set; }

    [Required(ErrorMessage = "Enter a reorder level.")]
    [Range(0, 1000000, ErrorMessage = "Reorder level must be 0 or more.")]
    [Display(Name = "Reorder level (this supplier)")]
    public int? ReorderLevel { get; set; } = 10;
}

public class EditOfferViewModel
{
    public int ProductSupplierId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public bool IsPreferred { get; set; }
    public int QuantityInStock { get; set; }

    [Required(ErrorMessage = "Enter the price.")]
    [Range(0.01, 99999999.99, ErrorMessage = "Price must be greater than 0.")]
    [Display(Name = "Price per unit")]
    public decimal? SupplierPrice { get; set; }

    [Required(ErrorMessage = "Enter a reorder level.")]
    [Range(0, 1000000, ErrorMessage = "Reorder level must be 0 or more.")]
    [Display(Name = "Reorder level (this supplier)")]
    public int? ReorderLevel { get; set; }
}

// ==================================================================== Purchase orders

public class PurchaseOrderListViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public int? SupplierId { get; set; }

    [DataType(DataType.Date)]
    public DateTime? From { get; set; }

    [DataType(DataType.Date)]
    public DateTime? To { get; set; }

    public PagedList<PurchaseOrderDto.ListItem> Orders { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public IEnumerable<SelectListItem> Suppliers { get; set; } = Enumerable.Empty<SelectListItem>();
    public bool HasFilters =>
        !string.IsNullOrEmpty(Status)
        || SupplierId.HasValue
        || From.HasValue
        || To.HasValue
        || !string.IsNullOrWhiteSpace(Search);
}

public class OrderLineInput
{
    public int ProductId { get; set; }

    [Range(0, 1000000, ErrorMessage = "Quantity must be 0 or more.")]
    public int? Quantity { get; set; }

    // Shown only (filled again by the controller on every request).
    public string ProductName { get; set; } = string.Empty;
    public string SKU { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool IsPreferred { get; set; }
    public int AvailableQuantity { get; set; }
    public int ReorderLevel { get; set; }
    public int QuantityReceived { get; set; }
    public bool LockedPrice { get; set; }
}

// Create (choose a supplier, then quantities for its products) and edit (Ordered orders: new quantities).
public class PurchaseOrderFormViewModel
{
    public int? PurchaseOrderId { get; set; }
    public string? OrderNumber { get; set; }
    public bool IsEdit => PurchaseOrderId.HasValue;

    public int? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;

    public List<OrderLineInput> Lines { get; set; } = new();

    // Step 1 of create: the active suppliers to choose from.
    public List<SupplierDto.ListItem> SupplierChoices { get; set; } = new();
}

// ==================================================================== Stock

public class TransactionListViewModel
{
    public string? Search { get; set; }

    [DataType(DataType.Date)]
    public DateTime? From { get; set; }

    [DataType(DataType.Date)]
    public DateTime? To { get; set; }

    public int? ProductId { get; set; }
    public string? Type { get; set; }
    public PagedList<StockDto.TransactionItem> Transactions { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public IEnumerable<SelectListItem> Products { get; set; } = Enumerable.Empty<SelectListItem>();
    public bool HasFilters =>
        From.HasValue
        || To.HasValue
        || ProductId.HasValue
        || !string.IsNullOrEmpty(Type)
        || !string.IsNullOrWhiteSpace(Search);
}

public class ReorderListViewModel
{
    public PagedList<StockDto.ReorderItem> Items { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
}

// Model of the _OfferLine partial (product create form). Index is the row number, or "__i__" in the template.
public record OfferLineRow(
    string Index,
    SupplierOfferInput Line,
    List<SupplierDto.ListItem> Suppliers,
    string SupplierError,
    string PriceError
);
