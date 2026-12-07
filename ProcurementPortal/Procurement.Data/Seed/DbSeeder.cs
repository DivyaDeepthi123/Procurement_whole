using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Procurement.Data.Context;
using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Data.Seed;

// Runs at startup: applies pending migrations, then creates the SystemAdmin if there isn't one.
// Roles themselves are seeded by the migrations (see AppDbContext, HasData on Role).
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, SeedAdminOptions admin, ILogger logger)
    {
        await db.Database.MigrateAsync();

        var systemAdminRoleId = AppDbContext.RoleIdOf(RoleName.SystemAdmin);
        if (await db.Users.AnyAsync(u => u.RoleId == systemAdminRoleId))
            return;

        var password = string.IsNullOrWhiteSpace(admin.Password)
            ? GenerateTemporaryPassword()
            : admin.Password;

        var user = new User
        {
            FirstName = admin.FirstName,
            LastName = admin.LastName,
            // Same rule as other users: first letter of first name + last name ("sadmin").
            Username = $"{admin.FirstName[..1]}{admin.LastName}".ToLowerInvariant(),
            Email = admin.Email,
            RoleId = systemAdminRoleId,
            ManagerId = null,
            MustChangePassword = true,
            IsActive = true,
            CreatedAt = DateTime.Now
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);

        db.Users.Add(user);
        await db.SaveChangesAsync();

        if (string.IsNullOrWhiteSpace(admin.Password))
            logger.LogWarning(
                "Created SystemAdmin '{Username}' with temporary password: {Password} (must be changed at first login)",
                user.Username, password);
        else
            logger.LogInformation("Created SystemAdmin '{Username}'.", user.Username);
    }

    private static string GenerateTemporaryPassword(int length = 12)
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", lower = "abcdefghijkmnpqrstuvwxyz",
                     digits = "23456789", symbols = "!@#$%&*?";
        const string all = upper + lower + digits + symbols;

        // One of each character class, the rest random, then shuffled.
        var chars = new List<char>
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)],
            lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digits[RandomNumberGenerator.GetInt32(digits.Length)],
            symbols[RandomNumberGenerator.GetInt32(symbols.Length)]
        };
        while (chars.Count < length)
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);

        return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray());
    }
}
