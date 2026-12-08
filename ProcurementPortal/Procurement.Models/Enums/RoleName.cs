namespace Procurement.Models.Enums;

//Allowed values for Roles.RoleName (CHECK constraint).
//The number is the role's RoleId in the Roles table - never change an existing number.
public enum RoleName
{
    SystemAdmin = 1,
    InventoryAdmin = 2,
    Manager = 3,
    Employee = 4
}
