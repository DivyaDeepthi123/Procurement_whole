namespace Procurement.Web.Auth;

// Role names for [Authorize(Roles = ...)] on the MVC pages. They match Roles.RoleName in the database,
// which is what the cookie's role claim carries. The services check roles again themselves.
public static class AppRoles
{
    public const string SystemAdmin = "SystemAdmin";
    public const string InventoryAdmin = "InventoryAdmin";
    public const string Manager = "Manager";
    public const string Employee = "Employee";

    // Role ids seeded by the migrations (Roles table). UserDto.Save takes a RoleId.
    public const int InventoryAdminId = 2;
    public const int ManagerId = 3;
    public const int EmployeeId = 4;

    // Roles a SystemAdmin may give to a new or edited user (a SystemAdmin can't be created).
    public static readonly IReadOnlyList<(int Id, string Name, string Label)> Assignable = new[]
    {
        (ManagerId, Manager, "Manager"),
        (EmployeeId, Employee, "Employee"),
        (InventoryAdminId, InventoryAdmin, "Inventory Admin")
    };

    public static string Label(string? roleName) => roleName switch
    {
        SystemAdmin => "System Admin",
        InventoryAdmin => "Inventory Admin",
        Manager => "Manager",
        Employee => "Employee",
        _ => roleName ?? string.Empty
    };
}
