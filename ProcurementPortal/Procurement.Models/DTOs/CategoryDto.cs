using System.ComponentModel.DataAnnotations;

namespace Procurement.Models.DTOs;

// Category screens and API (InventoryAdmin).
public static class CategoryDto
{
    // Create and update take the same single field.
    public class Save
    {
        [Required, MaxLength(100)]
        public string CategoryName { get; set; } = string.Empty;
    }

    public class ListItem
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;

        // How many products (active and inactive) use this category.
        public int ProductCount { get; set; }

        // Inactive categories can't be given to products (existing products keep theirs).
        public bool IsActive { get; set; }
    }
}
