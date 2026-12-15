namespace Procurement.Web.Api.Auth;

// Role names for [Authorize(Roles = ...)] on the API controllers. They must match Roles.RoleName in the
// database, which is what the token's "role" claim carries. The services check roles again themselves.
public static class ApiRoles
{
    public const string SystemAdmin = "SystemAdmin";
    public const string InventoryAdmin = "InventoryAdmin";
    public const string Manager = "Manager";
    public const string Employee = "Employee";

    public const string SystemAdminOrManager = SystemAdmin + "," + Manager;
}
