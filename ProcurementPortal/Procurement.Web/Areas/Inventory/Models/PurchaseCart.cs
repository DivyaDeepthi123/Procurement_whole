using System.Text.Json;

namespace Procurement.Web.Areas.Inventory.Models;

// The Inventory Admin's purchase cart. Kept in the browser session only (no database table): it is
// emptied when the user signs out or the session expires. Placing the cart creates one purchase order
// per supplier; prices shown here are the ones at the time of adding, and the order takes the
// supplier's current price when it is placed.
public class CartLine
{
    public int ProductSupplierId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string SKU { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal Total => UnitPrice * Quantity;
}

public static class PurchaseCart
{
    private const string Key = "Inventory.PurchaseCart";

    public static List<CartLine> Get(ISession session)
    {
        var json = session.GetString(Key);
        return string.IsNullOrEmpty(json) ? new() : JsonSerializer.Deserialize<List<CartLine>>(json) ?? new();
    }

    public static void Save(ISession session, List<CartLine> lines)
    {
        if (lines.Count == 0)
            session.Remove(Key);
        else
            session.SetString(Key, JsonSerializer.Serialize(lines));
    }

    // The same offer added again adds to its quantity.
    public static void Add(ISession session, CartLine line)
    {
        var lines = Get(session);
        var existing = lines.FirstOrDefault(l => l.ProductSupplierId == line.ProductSupplierId);
        if (existing is null)
            lines.Add(line);
        else
            existing.Quantity += line.Quantity;
        Save(session, lines);
    }

    public static int Count(ISession session) => Get(session).Count;
}

public class CartViewModel
{
    public List<CartLine> Lines { get; set; } = new();
    public IEnumerable<IGrouping<int, CartLine>> BySupplier =>
        Lines.GroupBy(l => l.SupplierId).OrderBy(g => g.First().SupplierName);
    public decimal Total => Lines.Sum(l => l.Total);

    // ProductSupplierIds that can no longer be ordered (offer, product or supplier deactivated).
    public HashSet<int> Unavailable { get; set; } = new();
}

