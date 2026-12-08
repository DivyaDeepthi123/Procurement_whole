using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Procurement.Data.Context;
using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Data.Seed;

// Runs at startup: applies pending migrations, then creates the SystemAdmin from .env if there isn't one.
// Roles themselves are seeded by the migrations (see AppDbContext, HasData on Role).
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, SeedAdminOptions admin, ILogger logger)
    {
        await db.Database.MigrateAsync();

        var systemAdminRoleId = AppDbContext.RoleIdOf(RoleName.SystemAdmin);
        if (await db.Users.AnyAsync(u => u.RoleId == systemAdminRoleId))
            return;

        Validate(admin);

        var user = new User
        {
            FirstName = admin.FirstName,
            LastName = admin.LastName,
            // Same rule as other users: first letter of first name + last name ("sadmin").
            Username = $"{admin.FirstName[..1]}{admin.LastName}".ToLowerInvariant(),
            Email = admin.Email,
            RoleId = systemAdminRoleId,   // always the SystemAdmin role (1)
            ManagerId = null,
            MustChangePassword = true,
            IsActive = true,
            CreatedAt = DateTime.Now
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, admin.Password);

        db.Users.Add(user);
        await db.SaveChangesAsync();

        logger.LogInformation("Created SystemAdmin '{Username}' from .env.", user.Username);
    }

    // Fails fast with a message that names the missing .env line.
    private static void Validate(SeedAdminOptions admin)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(admin.FirstName)) missing.Add("SeedAdmin__FirstName");
        if (string.IsNullOrWhiteSpace(admin.LastName)) missing.Add("SeedAdmin__LastName");
        if (string.IsNullOrWhiteSpace(admin.Email)) missing.Add("SeedAdmin__Email");
        if (string.IsNullOrWhiteSpace(admin.Password)) missing.Add("SeedAdmin__Password");

        if (missing.Count > 0)
            throw new InvalidOperationException(
                $"Cannot create the SystemAdmin: missing {string.Join(", ", missing)} in .env.");
    }
}
