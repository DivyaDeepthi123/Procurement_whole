using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Procurement.Business.Interfaces;
using Procurement.Data.Context;
using Procurement.Data.Repositories.Interfaces;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;

namespace Procurement.Business.Services;

public class UserService : IUserService
{
    private const int NameMaxLength = 50;

    private readonly IUnitOfWork _uow;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly ILogger<UserService> _logger;

    public UserService(IUnitOfWork uow, IPasswordHasher<User> passwordHasher, ILogger<UserService> logger)
    {
        _uow = uow;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

    // ================================================================ Login

    public async Task<UserDto.Response> LoginAsync(string usernameOrEmail, string password)
    {
        var login = usernameOrEmail?.Trim() ?? string.Empty;
        if (login.Length == 0 || string.IsNullOrEmpty(password))
            throw new UnauthorizedAccessException("Invalid username or password.");

        var user =
            await _uow.Users.GetByUsernameAsync(login) ?? await _uow.Users.GetByEmailAsync(login.ToLowerInvariant());

        // Same message for an unknown user and a wrong password, so valid logins can't be guessed.
        if (user is null)
            throw new UnauthorizedAccessException("Invalid username or password.");

        var check = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (check == PasswordVerificationResult.Failed)
            throw new UnauthorizedAccessException("Invalid username or password.");

        if (!user.IsActive)
            throw new UnauthorizedAccessException(
                "Your account has been deactivated. Please contact the system administrator."
            );

        // The hasher asks for a re-hash when the stored hash uses older settings.
        if (check == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
            await SaveAsync();
        }

        return UserDto.Response.From(user);
    }

    // ================================================================ Every user

    public async Task<UserDto.Response> ChangePasswordAsync(int actorId, string currentPassword, string newPassword)
    {
        var actor = await GetActorAsync(actorId);

        if (
            string.IsNullOrEmpty(currentPassword)
            || _passwordHasher.VerifyHashedPassword(actor, actor.PasswordHash, currentPassword)
                == PasswordVerificationResult.Failed
        )
            throw new ArgumentException("Your current password is incorrect.");

        var weakness = CheckPasswordStrength(newPassword ?? string.Empty);
        if (weakness is not null)
            throw new ArgumentException(weakness);

        if (newPassword == currentPassword)
            throw new ArgumentException("The new password must be different from the current one.");

        actor.PasswordHash = _passwordHasher.HashPassword(actor, newPassword!);
        actor.MustChangePassword = false;
        actor.UpdatedAt = DateTime.Now;
        await SaveAsync();

        return UserDto.Response.From(actor);
    }

    public async Task<UserDto.Response> GetMyProfileAsync(int actorId)
    {
        var actor = await GetActorAsync(actorId);
        return UserDto.Response.From(actor);
    }

    public async Task<UserDto.Response> UpdateMyProfileAsync(int actorId, UserDto.UpdateDTO dto)
    {
        var actor = await GetActorAsync(actorId);

        await ApplyUpdateAsync(actor, dto);
        await SaveAsync();

        return UserDto.Response.From(actor);
    }

    // ================================================================ Manager

    public async Task<List<UserDto.Response>> GetMyTeamAsync(int actorId)
    {
        var manager = await GetActorInRoleAsync(actorId, "Manager");
        var team = await _uow.Users.GetDirectReportsAsync(manager.UserId);
        return team.Where(u => RoleOf(u) == "Employee")
            .Select(u => UserDto.Response.From(u, manager.FullName))
            .ToList();
    }

    public async Task<UserDto.Response> UpdateTeamMemberAsync(int actorId, int targetId, UserDto.UpdateDTO dto)
    {
        var manager = await GetActorInRoleAsync(actorId, "Manager");
        var employee = await GetUserAsync(targetId);

        if (!IsOwnEmployee(manager, employee))
            throw new UnauthorizedAccessException("You can only edit employees in your own team.");

        await ApplyUpdateAsync(employee, dto);
        await SaveAsync();

        return UserDto.Response.From(employee);
    }

    // ================================================================ SystemAdmin

    public async Task<UserDto.Created> CreateUserAsync(int actorId, UserDto.Save dto)
    {
        var admin = await GetActorInRoleAsync(actorId, "SystemAdmin");

        var roleEntity = await GetRoleAsync(dto.RoleId);
        var role = roleEntity.RoleName;
        if (role == "SystemAdmin")
            throw new InvalidOperationException("A SystemAdmin can't be created; there is only one.");

        var firstName = CleanName(dto.FirstName, "First name");
        var lastName = CleanName(dto.LastName, "Last name");
        var email = NormalizeEmail(dto.Email);
        EnsureCompanyEmail(email, currentEmail: null);

        if (await _uow.Users.EmailExistsAsync(email))
            throw new InvalidOperationException($"A user with the email '{email}' already exists.");

        var managerId = await ResolveManagerIdAsync(role, dto.ManagerId, admin, targetId: null);

        var user = new User
        {
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Username = await GenerateUsernameAsync(firstName, lastName),
            RoleId = roleEntity.RoleId,
            ManagerId = managerId,
            MustChangePassword = true,
            IsActive = true,
            CreatedAt = DateTime.Now,
        };

        var password = GeneratePassword();
        user.PasswordHash = _passwordHasher.HashPassword(user, password);

        await _uow.Users.AddAsync(user);
        await SaveAsync();

        var created = await GetUserAsync(user.UserId); // reload so Manager is loaded
        return new UserDto.Created
        {
            UserId = created.UserId,
            FirstName = created.FirstName,
            LastName = created.LastName,
            Username = created.Username,
            Email = created.Email,
            RoleId = created.RoleId,
            RoleName = role,
            ManagerId = created.ManagerId,
            ManagerName = created.Manager?.FullName,
            IsActive = created.IsActive,
            MustChangePassword = created.MustChangePassword,
            CreatedAt = created.CreatedAt,
            TemporaryPassword = password,
        };
    }

    public async Task<List<UserDto.Response>> GetAllUsersAsync(
        int actorId,
        string? search = null,
        int? roleId = null,
        bool? isActive = null
    )
    {
        await GetActorInRoleAsync(actorId, "SystemAdmin");

        IEnumerable<User> users = await _uow.Users.GetAllWithDetailsAsync();

        if (roleId.HasValue)
            users = users.Where(u => u.RoleId == roleId.Value);

        if (isActive.HasValue)
            users = users.Where(u => u.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            users = users.Where(u =>
                u.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.Username.Contains(term, StringComparison.OrdinalIgnoreCase)
                || u.Email.Contains(term, StringComparison.OrdinalIgnoreCase)
            );
        }

        return users.Select(u => UserDto.Response.From(u)).ToList();
    }

    public async Task<PagedResult<UserDto.Response>> GetUsersPageAsync(
        int actorId,
        PageQuery page,
        string? search = null,
        int? roleId = null,
        bool? isActive = null
    )
    {
        await GetActorInRoleAsync(actorId, "SystemAdmin");

        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var users = await _uow.Users.GetPagedAsync(page, term, roleId, isActive);
        return users.Map(u => UserDto.Response.From(u));
    }

    public async Task<UserDto.Response> GetUserByIdAsync(int actorId, int targetId)
    {
        await GetActorInRoleAsync(actorId, "SystemAdmin");
        var user = await GetUserAsync(targetId);
        return UserDto.Response.From(user);
    }

    public async Task<UserDto.Response> UpdateUserAsync(int actorId, int targetId, UserDto.Save dto)
    {
        var admin = await GetActorInRoleAsync(actorId, "SystemAdmin");
        var user = await GetUserAsync(targetId);

        var currentRole = RoleOf(user);
        var newRoleEntity = await GetRoleAsync(dto.RoleId);
        var newRole = newRoleEntity.RoleName;
        var email = NormalizeEmail(dto.Email);
        EnsureCompanyEmail(email, user.Email);

        if (await _uow.Users.EmailExistsAsync(email, excludeUserId: targetId))
            throw new InvalidOperationException($"A user with the email '{email}' already exists.");

        if (currentRole == "SystemAdmin")
        {
            // The SystemAdmin keeps their role and has no manager; only name and email can change.
            if (newRole != "SystemAdmin")
                throw new InvalidOperationException("The SystemAdmin's role can't be changed.");
        }
        else
        {
            if (newRole == "SystemAdmin")
                throw new InvalidOperationException("A user can't be made SystemAdmin; there is only one.");

            // A Manager moved to another role would leave their employees without a manager.
            if (currentRole == "Manager" && newRole != "Manager" && await HasActiveEmployeesAsync(targetId))
                throw new InvalidOperationException(
                    $"{user.FullName} still has active employees. Reassign them to another manager first."
                );

            var managerId = await ResolveManagerIdAsync(newRole, dto.ManagerId, admin, targetId);
            user.RoleId = newRoleEntity.RoleId;
            user.Role = newRoleEntity;
            user.ManagerId = managerId;
        }

        user.FirstName = CleanName(dto.FirstName, "First name");
        user.LastName = CleanName(dto.LastName, "Last name");
        user.Email = email;
        user.UpdatedAt = DateTime.Now;
        await SaveAsync();

        // Reload so Role and Manager reflect the changes.
        return UserDto.Response.From(await GetUserAsync(targetId));
    }

    // ================================================================ Deactivate / Reactivate

    public async Task DeactivateUserAsync(int actorId, int targetId)
    {
        var actor = await GetActorAsync(actorId);
        var user = await GetUserAsync(targetId);

        EnsureCanChangeStatus(actor, user, "deactivate");

        if (!user.IsActive)
            return;

        // A Manager can be deactivated while employees still report to them: those employees keep the
        // link for now and show "Needs manager" until the SystemAdmin moves them with ReassignTeamAsync or
        // AssignManagerAsync. Reactivating the manager does NOT give the team back: employees still linked
        // to them then are moved to the SystemAdmin (see ReactivateUserAsync).
        var now = DateTime.Now;
        user.IsActive = false;
        user.UpdatedAt = now;

        // An Employee's Pending requests are cancelled with them (nobody can approve them any more: the manager
        // no longer sees a deactivated employee's requests). Both commit together. Stock was never issued for a
        // Pending request, so nothing goes back to stock.
        await using var transaction = await _uow.BeginTransactionAsync();
        if (RoleOf(user) == "Employee")
        {
            foreach (var request in await _uow.PurchaseRequests.GetByEmployeeAsync(user.UserId, "Pending"))
                await _uow.PurchaseRequests.TryCancelPendingAsync(
                    request.RequestId,
                    "Cancelled automatically: the employee's account was deactivated.",
                    now
                );
        }
        await SaveAsync();
        await transaction.CommitAsync();
    }

    public async Task ReactivateUserAsync(int actorId, int targetId)
    {
        var actor = await GetActorAsync(actorId);
        var user = await GetUserAsync(targetId);

        EnsureCanChangeStatus(actor, user, "reactivate");

        if (user.IsActive)
            return;

        // An Employee must report to an active Manager.
        var manager = user.ManagerId is null ? null : await _uow.Users.GetWithDetailsAsync(user.ManagerId.Value);
        if (RoleOf(user) == "Employee" && (manager is null || !manager.IsActive || RoleOf(manager) != "Manager"))
            throw new InvalidOperationException(
                $"{user.FullName}'s manager is not an active Manager. Assign an active manager first."
            );

        // A reactivated Manager does not get their old team back. Employees still linked to them (never
        // moved while the manager was inactive) are parked on the SystemAdmin, which the database allows
        // (an Employee's ManagerId can't be empty), and keep showing "Needs manager" until assigned.
        // Only the SystemAdmin can reactivate a Manager, so the actor is the SystemAdmin here.
        if (RoleOf(user) == "Manager")
        {
            var leftBehind = await _uow.Users.FindAsync(u => u.ManagerId == user.UserId && u.Role.RoleName == "Employee");
            foreach (var e in leftBehind)
            {
                var tracked = await _uow.Users.GetByIdAsync(e.UserId);
                if (tracked is null)
                    continue;
                tracked.ManagerId = actor.UserId;
                tracked.UpdatedAt = DateTime.Now;
            }
        }

        user.IsActive = true;
        user.UpdatedAt = DateTime.Now;
        await SaveAsync();
    }

    // ================================================================ Reassign employees

    public async Task<int> ReassignTeamAsync(int actorId, int fromManagerId, int toManagerId)
    {
        var admin = await GetActorInRoleAsync(actorId, "SystemAdmin");
        if (fromManagerId == toManagerId)
            throw new InvalidOperationException("Choose a different manager.");

        var newManagerId = await ResolveManagerIdAsync("Employee", toManagerId, admin, targetId: null);
        var employees = await _uow.Users.FindAsync(u => u.ManagerId == fromManagerId && u.Role.RoleName == "Employee");
        foreach (var e in employees)
        {
            var tracked = await _uow.Users.GetByIdAsync(e.UserId);
            if (tracked is null)
                continue;
            tracked.ManagerId = newManagerId;
            tracked.UpdatedAt = DateTime.Now;
        }

        if (employees.Count > 0)
            await SaveAsync();
        return employees.Count;
    }

    public async Task<UserDto.Response> AssignManagerAsync(int actorId, int employeeId, int managerId)
    {
        var admin = await GetActorInRoleAsync(actorId, "SystemAdmin");
        var employee = await GetUserAsync(employeeId);
        if (RoleOf(employee) != "Employee")
            throw new InvalidOperationException("Only an employee can be assigned to a manager.");

        employee.ManagerId = await ResolveManagerIdAsync("Employee", managerId, admin, employeeId);
        employee.UpdatedAt = DateTime.Now;
        await SaveAsync();
        return UserDto.Response.From(await GetUserAsync(employeeId));
    }

    // ================================================================ Permission checks

    // The user's role name, e.g. "Manager". The user must be loaded with Role.
    private static string RoleOf(User user) => user.Role.RoleName;

    // The logged-in user (tracked, with Role and Manager). Unknown or deactivated users can do nothing,
    // even if they still have a session from before they were deactivated.
    private async Task<User> GetActorAsync(int actorId)
    {
        var actor = await _uow.Users.GetWithDetailsAsync(actorId);
        if (actor is null || !actor.IsActive)
            throw new UnauthorizedAccessException("Your account is not active.");
        return actor;
    }

    private async Task<User> GetActorInRoleAsync(int actorId, string role)
    {
        var actor = await GetActorAsync(actorId);
        if (RoleOf(actor) != role)
            throw new UnauthorizedAccessException($"Only a {role} can perform this action.");
        return actor;
    }

    // Tracked, with Role and Manager.
    private async Task<User> GetUserAsync(int userId) =>
        await _uow.Users.GetWithDetailsAsync(userId) ?? throw new KeyNotFoundException($"User {userId} was not found.");

    private static bool IsOwnEmployee(User manager, User target) =>
        RoleOf(target) == "Employee" && target.ManagerId == manager.UserId;

    //   SystemAdmin -> any Manager, Employee or InventoryAdmin
    //   Manager     -> only Employees whose ManagerId is the manager
    //   Nobody      -> themselves or a SystemAdmin
    private static void EnsureCanChangeStatus(User actor, User target, string action)
    {
        if (target.UserId == actor.UserId)
            throw new InvalidOperationException($"You can't {action} yourself.");

        if (RoleOf(target) == "SystemAdmin")
            throw new InvalidOperationException($"A SystemAdmin can't be {action}d.");

        var allowed = RoleOf(actor) switch
        {
            "SystemAdmin" => true,
            "Manager" => IsOwnEmployee(actor, target),
            _ => false,
        };

        if (!allowed)
            throw new UnauthorizedAccessException($"You are not allowed to {action} this user.");
    }

    private Task<bool> HasActiveEmployeesAsync(int managerId) =>
        _uow.Users.AnyAsync(u => u.ManagerId == managerId && u.IsActive);

    // Who a user reports to (matches the CK_Users_Manager constraint):
    //   Employee -> an active Manager (required);  Manager / InventoryAdmin -> the SystemAdmin.
    private async Task<int> ResolveManagerIdAsync(string role, int? requestedManagerId, User admin, int? targetId)
    {
        if (role is "Manager" or "InventoryAdmin")
            return admin.UserId;

        if (requestedManagerId is null)
            throw new InvalidOperationException("An employee must have a manager.");

        if (requestedManagerId == targetId)
            throw new InvalidOperationException("A user can't be their own manager.");

        var manager = await _uow.Users.GetWithDetailsAsync(requestedManagerId.Value);
        if (manager is null || !manager.IsActive || RoleOf(manager) != "Manager")
            throw new InvalidOperationException("The selected manager must be an active user with the Manager role.");

        return manager.UserId;
    }

    // ================================================================ Helpers

    // Saves; a change the database refuses becomes an InvalidOperationException with a readable message.
    private async Task SaveAsync()
    {
        if (await ServiceHelpers.TrySaveAsync(_uow, _logger) is { } error)
            throw new InvalidOperationException(error);
    }

    // Name and email: the fields every UserDto.Update carries. Email must stay unique.
    private async Task ApplyUpdateAsync(User user, UserDto.UpdateDTO dto)
    {
        var email = NormalizeEmail(dto.Email);
        EnsureCompanyEmail(email, user.Email);
        if (await _uow.Users.EmailExistsAsync(email, excludeUserId: user.UserId))
            throw new InvalidOperationException($"A user with the email '{email}' already exists.");

        user.FirstName = CleanName(dto.FirstName, "First name");
        user.LastName = CleanName(dto.LastName, "Last name");
        user.Email = email;
        user.UpdatedAt = DateTime.Now;
    }

    private async Task<Role> GetRoleAsync(int roleId) =>
        await _uow.Roles.GetByIdAsync(roleId) ?? throw new ArgumentException($"Role {roleId} does not exist.");

    private static string CleanName(string? value, string field)
    {
        var name = value?.Trim() ?? string.Empty;
        if (name.Length == 0)
            throw new ArgumentException($"{field} is required.");
        if (name.Length > NameMaxLength)
            throw new ArgumentException($"{field} can't be longer than {NameMaxLength} characters.");
        return name;
    }

    // Only company addresses can be given to a user. Checked when an email is set or changed, so an
    // existing user with an older address can still save other changes without retyping it.
    public const string AllowedEmailDomain = "@techwave.com";

    private static void EnsureCompanyEmail(string normalizedEmail, string? currentEmail)
    {
        if (string.Equals(normalizedEmail, currentEmail?.Trim(), StringComparison.OrdinalIgnoreCase))
            return;
        if (normalizedEmail.Length <= AllowedEmailDomain.Length || !normalizedEmail.EndsWith(AllowedEmailDomain, StringComparison.Ordinal))
            throw new ArgumentException($"Use a company email address ending in {AllowedEmailDomain}.");
    }

    private static string NormalizeEmail(string? email)
    {
        var value = email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (value.Length == 0)
            throw new ArgumentException("Email is required.");
        return value;
    }

    // First letter of first name + last name, e.g. "Ravi Kumar" -> "rkumar" (same rule as DbSeeder).
    // If taken, a number is added: rkumar2, rkumar3, ...
    private async Task<string> GenerateUsernameAsync(string firstName, string lastName)
    {
        var baseName = new string(
            $"{firstName[..1]}{lastName}".ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()
        );
        if (baseName.Length == 0)
            baseName = "user";
        if (baseName.Length > 45)
            baseName = baseName[..45];

        var username = baseName;
        for (var n = 2; await _uow.Users.UsernameExistsAsync(username); n++)
            username = $"{baseName}{n}";

        return username;
    }

    // Same strength as the generated temporary passwords: at least 8 characters with an upper-case letter,
    // a lower-case letter, a digit and a symbol. Returns what is missing, or null.
    private static string? CheckPasswordStrength(string password)
    {
        if (password.Length < 8)
            return "The new password must be at least 8 characters long.";
        if (
            !password.Any(char.IsUpper)
            || !password.Any(char.IsLower)
            || !password.Any(char.IsDigit)
            || password.All(char.IsLetterOrDigit)
        )
            return "The new password must contain an upper-case letter, a lower-case letter, a digit and a symbol.";
        return null;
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
            symbols[RandomNumberGenerator.GetInt32(symbols.Length)],
        };
        while (chars.Count < 10)
            chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);

        // Shuffle so the required characters aren't always at the start.
        return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray());
    }
}
