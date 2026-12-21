using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.Entities;

public class Category
{
    [Key]
    public int CategoryId { get; set; }

    [Required, MaxLength(100)]
    public string CategoryName { get; set; } = string.Empty;

    // Soft delete: an inactive category can't be given to new products; existing products keep it.
    public bool IsActive { get; set; } = true;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
