using System.Text.Json;

namespace Procurement.Web.Areas.Employee.Models;

// The Employee's request cart: catalog items collected before raising one purchase request.
// Kept in the browser session only (no database table): it is emptied when the user signs in or out or
// the session expires. Prices shown are the ones at the time of adding; the request locks the supplier's
// price when it is submitted.
public class RequestCartLine
{
    public int ProductSupplierId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string SKU { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal Total => UnitPrice * Quantity;
}

public static class RequestCart
{
    private const string Key = "Employee.RequestCart";

    public static List<RequestCartLine> Get(ISession session)
    {
        var json = session.GetString(Key);
        return string.IsNullOrEmpty(json)
            ? new()
            : JsonSerializer.Deserialize<List<RequestCartLine>>(json) ?? new();
    }

    public static void Save(ISession session, List<RequestCartLine> lines)
    {
        if (lines.Count == 0)
            session.Remove(Key);
        else
            session.SetString(Key, JsonSerializer.Serialize(lines));
    }

    // The same offer added again adds to its quantity.
    public static void Add(ISession session, RequestCartLine line)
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

public class RequestCartViewModel
{
    public List<RequestCartLine> Lines { get; set; } = new();
    public decimal Total => Lines.Sum(l => l.Total);

    // ProductSupplierId -> why the line can't be requested now ("No longer available" / "Out of stock").
    public Dictionary<int, string> Problems { get; set; } = new();
}
