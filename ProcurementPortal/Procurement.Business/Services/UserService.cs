using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Procurement.Business.Interfaces;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Models.Enums;

namespace Procurement.Business.Services;

public class UserService : IUserService
{
    private readonly IUnitOfWork _uow;
    private readonly IPasswordHasher<User> _passwordHasher;

    public UserService(IUnitOfWork uow, IPasswordHasher<User> passwordHasher)
    {
        _uow = uow;
        _passwordHasher = passwordHasher;
    }

    // All users with their Role and Manager.
    public Task<List<User>> GetAllAsync() => _uow.Users.GetAllWithDetailsAsync();

    public Task<User?> GetByIdAsync(int userId) => _uow.Users.GetWithDetailsAsync(userId);

    public async Task<UserCreatedResponseDto> CreateAsync(UserRequestDto dto)
    {
        if (dto.Role == RoleName.SystemAdmin)
            throw new InvalidOperationException("A SystemAdmin can't be created; there is only one.");

        // Managers and InventoryAdmins report to the SystemAdmin; Employees to the manager chosen.
        var managerId = dto.ManagerId;
        if (dto.Role is RoleName.Manager or RoleName.InventoryAdmin)
        {
            var systemAdmin = (await _uow.Users.GetActiveByRoleAsync(RoleName.SystemAdmin)).First();
            managerId = systemAdmin.UserId;
        }

        var user = new User
        {
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            Email = dto.Email.Trim().ToLowerInvariant(),
            Username = await GenerateUsernameAsync(dto.FirstName.Trim(), dto.LastName.Trim()),
            RoleId = AppDbContext.RoleIdOf(dto.Role),
            ManagerId = managerId,
            MustChangePassword = true,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        var password = GeneratePassword();
        user.PasswordHash = _passwordHasher.HashPassword(user, password);

        await _uow.Users.AddAsync(user);
        await _uow.SaveChangesAsync();

        return new UserCreatedResponseDto
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Role = dto.Role,
            Username = user.Username,
            TemporaryPassword = password
        };
    }

    // First letter of first name + last name, e.g. "Ravi Kumar" -> "rkumar" (same rule as DbSeeder).
    // If taken, a number is added: rkumar2, rkumar3, ...
    private async Task<string> GenerateUsernameAsync(string firstName, string lastName)
    {
        var baseName = new string($"{firstName[..1]}{lastName}".ToLowerInvariant()
                                  .Where(char.IsLetterOrDigit).ToArray());
        if (baseName.Length > 45)
            baseName = baseName[..45];

        var username = baseName;
        for (var n = 2; await _uow.Users.UsernameExistsAsync(username); n++)
            username = $"{baseName}{n}";

        return username;
    }

    // Random 10-character password with an upper-case letter, a lower-case letter, a digit and a symbol.
    private static string GeneratePassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnpqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "@#$!";
        const string all = upper + lower + digits + symbols;

        var chars = new List<char>
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)],
            lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digits[RandomNumberGenerator.GetInt32(digits.Length)],
            symbols[RandomNumberGenerator.GetInt32(symbols.Length)]
        };
        while (chars.Count < 10)
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);

        // Shuffle so the required characters aren't always at the start.
        return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray());
    }

    // Returns false if the user doesn't exist. Password and CreatedAt are not changed here.
    public async Task<bool> UpdateAsync(User user)
    {
        var existing = await _uow.Users.GetByIdAsync(user.UserId);
        if (existing is null)
            return false;

        existing.FirstName = user.FirstName;
        existing.LastName = user.LastName;
        existing.Username = user.Username;
        existing.Email = user.Email;
        existing.RoleId = user.RoleId;
        existing.ManagerId = user.ManagerId;
        existing.IsActive = user.IsActive;
        existing.UpdatedAt = DateTime.Now;

        await _uow.SaveChangesAsync();
        return true;
    }

    // Soft delete: the user stays in the database (with their history) but IsActive = false.
    // Returns false if the user doesn't exist.
    public async Task<bool> DeactivateAsync(int userId)
    {
        var user = await _uow.Users.GetByIdAsync(userId);
        if (user is null)
            return false;

        user.IsActive = false;
        user.UpdatedAt = DateTime.Now;
        await _uow.SaveChangesAsync();
        return true;
    }
}
