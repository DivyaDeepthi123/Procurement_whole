using System.ComponentModel.DataAnnotations;
using Procurement.Models.DTOs;
using Procurement.Web.ViewModels;

namespace Procurement.Web.Areas.Employee.Models;

public class CatalogViewModel
{
    public string? Search { get; set; }
    public string? Category { get; set; }
    public string? Supplier { get; set; }
    public List<string> Categories { get; set; } = new();
    public List<string> Suppliers { get; set; } = new();
    public PagedList<ProductDto.CatalogItem> Items { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public bool HasFilters =>
        !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Category) || !string.IsNullOrEmpty(Supplier);
}

public class MyRequestsViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public PagedList<PurchaseRequestDto.ListItem> Requests { get; set; } = null!;
    public PagerModel Pager { get; set; } = null!;
    public bool HasFilters => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrEmpty(Status);
}

public class RequestLineInput
{
    [Required(ErrorMessage = "Choose a product and supplier.")]
    [Display(Name = "Product / supplier")]
    public int? ProductSupplierId { get; set; }

    [Required(ErrorMessage = "Enter a quantity.")]
    [Range(1, 100000, ErrorMessage = "Quantity must be between 1 and 100,000.")]
    public int? Quantity { get; set; } = 1;
}

// One choice in the product / supplier drop-down.
public record OfferOption(
    int ProductSupplierId,
    string ProductName,
    string SupplierName,
    decimal Price,
    bool IsPreferred,
    bool InStock,
    string CategoryName
);

// Create (all fields) and edit (lines only: the backend's update takes the lines, not the date or description).
public class RequestFormViewModel : IValidatableObject
{
    public int? RequestId { get; set; }
    public string? RequestNumber { get; set; }
    public bool IsEdit => RequestId.HasValue;

    [DataType(DataType.Date)]
    [Display(Name = "Required by")]
    public DateTime? RequiredDate { get; set; }

    [MaxLength(500, ErrorMessage = "Description can't be longer than 500 characters.")]
    [Display(Name = "Description / justification")]
    public string? Description { get; set; }

    public List<RequestLineInput> Items { get; set; } = new();

    // Started from the request cart: the cart is emptied once the request is created.
    public bool FromCart { get; set; }

    public List<OfferOption> Offers { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsEdit)
        {
            if (RequiredDate is null)
                yield return new ValidationResult(
                    "Choose the date you need the items by.",
                    new[] { nameof(RequiredDate) }
                );
            else if (RequiredDate.Value.Date < DateTime.Today)
                yield return new ValidationResult(
                    "Required date can't be in the past.",
                    new[] { nameof(RequiredDate) }
                );
        }

        if (Items.Count == 0)
            yield return new ValidationResult("Add at least one item.", new[] { nameof(Items) });

        var duplicates = Items
            .Where(i => i.ProductSupplierId.HasValue)
            .GroupBy(i => i.ProductSupplierId)
            .Any(g => g.Count() > 1);
        if (duplicates)
            yield return new ValidationResult(
                "The same product from the same supplier is listed more than once. Combine them into one line.",
                new[] { nameof(Items) }
            );
    }

    public List<PurchaseRequestDto.ItemInput> ToItems() =>
        Items
            .Select(i => new PurchaseRequestDto.ItemInput
            {
                ProductSupplierId = i.ProductSupplierId ?? 0,
                Quantity = i.Quantity ?? 0,
            })
            .ToList();
}

// Model of the _RequestLine partial. Index is the row number, or "__i__" in the template (site.js renumbers rows).
public record RequestLineRow(
    string Index,
    RequestLineInput Line,
    List<OfferOption> Offers,
    string OfferError,
    string QuantityError
);
