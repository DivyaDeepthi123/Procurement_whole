namespace Procurement.Web.ViewModels;

// Home page after sign-in: a few numbers and shortcuts for the user's role.
public class DashboardViewModel
{
    public string RoleLabel { get; set; } = string.Empty;
    public List<StatTile> Stats { get; set; } = new();
    public List<QuickLink> Links { get; set; } = new();

    public record StatTile(string Label, int Value, string? Url = null);
    public record QuickLink(string Title, string Description, string Url);
}
