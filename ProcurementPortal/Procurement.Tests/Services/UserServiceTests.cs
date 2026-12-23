using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Models.DTOs;
using Procurement.Models.Entities;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class UserServiceTests
{
    private const int AdminId = 1;
    private const int ManagerId = 5;
    private const int EmployeeId = 10;
    private const string GoodPassword = "Secret1!";
    private readonly FakeUnitOfWork _uow = new();
    private readonly Mock<IPasswordHasher<User>> _hasher = new();
    private readonly UserService _service;
    private readonly User _admin;
    private readonly User _manager;
    private readonly User _employee;

    public UserServiceTests()
    {
        _admin = _uow.AddUser(Build.User(AdminId, "SystemAdmin", firstName: "Sam", lastName: "Admin"));
        _manager = _uow.AddUser(Build.User(ManagerId, "Manager", managerId: AdminId, firstName: "Mia", lastName: "Lee"));
        _employee = _uow.AddUser(Build.User(EmployeeId, "Employee", managerId: ManagerId, firstName: "Ravi", lastName: "Kumar"));
        _employee.Manager = _manager;

        // Only GoodPassword matches; every other password fails (Failed is the enum default).
        _hasher.Setup(h => h.VerifyHashedPassword(It.IsAny<User>(), It.IsAny<string>(), GoodPassword))
            .Returns(PasswordVerificationResult.Success);
        _hasher.Setup(h => h.HashPassword(It.IsAny<User>(), It.IsAny<string>()))
            .Returns((User _, string password) => $"hashed:{password}");

        _service = new UserService(_uow.Object, _hasher.Object, NullLogger<UserService>.Instance);
    }

    private static UserDto.Save Save(string role, int? managerId = null, string first = "Anita", string last = "Rao",
        string email = "anita.rao@techwave.com") =>
        new()
        {
            FirstName = first, LastName = last, Email = email, RoleId = Build.RoleIdOf(role), ManagerId = managerId,
        };

    // ---------------------------------------------------------------- Login

    [Fact]
    public async Task Login_ByUsername_ReturnsUser()
    {
        var response = await _service.LoginAsync("  user10 ", GoodPassword);

        Assert.Equal(EmployeeId, response.UserId);
        Assert.Equal("Employee", response.RoleName);
    }

    [Fact]
    public async Task Login_ByEmail_IgnoresCase()
    {
        var response = await _service.LoginAsync("USER10@TECHWAVE.COM", GoodPassword);

        Assert.Equal(EmployeeId, response.UserId);
    }

    [Theory]
    [InlineData("", GoodPassword)]
    [InlineData("   ", GoodPassword)]
    [InlineData("user10", "")]
    [InlineData("nobody", GoodPassword)]
    [InlineData("user10", "wrong")]
    public async Task Login_BadCredentials_GiveTheSameMessage(string login, string password)
    {
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.LoginAsync(login, password));

        Assert.Equal("Invalid username or password.", ex.Message);
    }

    [Fact]
    public async Task Login_DeactivatedUserWithRightPassword_IsTold()
    {
        _employee.IsActive = false;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.LoginAsync("user10", GoodPassword));

        Assert.Contains("deactivated", ex.Message);
    }

    [Fact]
    public async Task Login_DeactivatedUserWithWrongPassword_DoesNotRevealStatus()
    {
        _employee.IsActive = false;

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.LoginAsync("user10", "wrong"));

        Assert.Equal("Invalid username or password.", ex.Message);
    }

    [Fact]
    public async Task Login_RehashNeeded_StoresNewHash()
    {
        _hasher.Setup(h => h.VerifyHashedPassword(It.IsAny<User>(), It.IsAny<string>(), GoodPassword))
            .Returns(PasswordVerificationResult.SuccessRehashNeeded);

        await _service.LoginAsync("user10", GoodPassword);

        Assert.Equal($"hashed:{GoodPassword}", _employee.PasswordHash);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Login_Success_DoesNotSave()
    {
        await _service.LoginAsync("user10", GoodPassword);

        _uow.VerifySaved(Times.Never());
    }

    // ---------------------------------------------------------------- Change password

    [Fact]
    public async Task ChangePassword_StoresHashAndClearsMustChange()
    {
        var response = await _service.ChangePasswordAsync(EmployeeId, GoodPassword, "NewPass9#");

        Assert.Equal("hashed:NewPass9#", _employee.PasswordHash);
        Assert.False(_employee.MustChangePassword);
        Assert.False(response.MustChangePassword);
        Assert.NotNull(_employee.UpdatedAt);
        _uow.VerifySaved(Times.Once());
    }

    [Theory]
    [InlineData("")]
    [InlineData("wrong")]
    public async Task ChangePassword_WrongCurrent_Throws(string current)
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _service.ChangePasswordAsync(EmployeeId, current, "NewPass9#"));

        Assert.Equal("Your current password is incorrect.", ex.Message);
    }

    [Theory]
    [InlineData("Ab1!")]      // too short
    [InlineData("newpass9#")] // no upper-case letter
    [InlineData("NEWPASS9#")] // no lower-case letter
    [InlineData("NewPass!#")] // no digit
    [InlineData("NewPass99")] // no symbol
    [InlineData("")]
    public async Task ChangePassword_WeakNewPassword_Throws(string newPassword)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.ChangePasswordAsync(EmployeeId, GoodPassword, newPassword));
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task ChangePassword_SameAsCurrent_Throws()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.ChangePasswordAsync(EmployeeId, GoodPassword, GoodPassword));

        Assert.Contains("different", ex.Message);
    }

    [Fact]
    public async Task ChangePassword_InactiveUser_Throws()
    {
        _employee.IsActive = false;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.ChangePasswordAsync(EmployeeId, GoodPassword, "NewPass9#"));
    }

    // ---------------------------------------------------------------- Own profile

    [Fact]
    public async Task UpdateMyProfile_TrimsNamesAndNormalizesEmail()
    {
        var response = await _service.UpdateMyProfileAsync(EmployeeId, new UserDto.UpdateDTO
        {
            FirstName = "  Ravi ", LastName = " K ", Email = " RAVI.K@TECHWAVE.COM ",
        });

        Assert.Equal("Ravi", _employee.FirstName);
        Assert.Equal("K", _employee.LastName);
        Assert.Equal("ravi.k@techwave.com", response.Email);
        _uow.VerifySaved(Times.Once());
    }

    [Theory]
    [InlineData("ravi@gmail.com")]
    [InlineData("@techwave.com")]
    [InlineData("ravi@techwave.com.evil.io")]
    public async Task UpdateMyProfile_NonCompanyEmail_Throws(string email)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.UpdateMyProfileAsync(EmployeeId,
            new UserDto.UpdateDTO { FirstName = "Ravi", LastName = "Kumar", Email = email }));
    }

    [Fact]
    public async Task UpdateMyProfile_KeepingOldNonCompanyEmail_IsAllowed()
    {
        _employee.Email = "ravi@legacy.org";

        await _service.UpdateMyProfileAsync(EmployeeId,
            new UserDto.UpdateDTO { FirstName = "Ravi", LastName = "Kumar", Email = "Ravi@Legacy.org" });

        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task UpdateMyProfile_EmailOfAnotherUser_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateMyProfileAsync(EmployeeId,
            new UserDto.UpdateDTO { FirstName = "Ravi", LastName = "Kumar", Email = "user5@techwave.com" }));
    }

    [Theory]
    [InlineData("", "Kumar", "First name is required.")]
    [InlineData("Ravi", "  ", "Last name is required.")]
    public async Task UpdateMyProfile_MissingName_Throws(string first, string last, string message)
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _service.UpdateMyProfileAsync(EmployeeId,
            new UserDto.UpdateDTO { FirstName = first, LastName = last, Email = "user10@techwave.com" }));

        Assert.Equal(message, ex.Message);
    }

    [Fact]
    public async Task UpdateMyProfile_NameTooLong_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.UpdateMyProfileAsync(EmployeeId,
            new UserDto.UpdateDTO { FirstName = new string('a', 51), LastName = "K", Email = "user10@techwave.com" }));
    }

    [Fact]
    public async Task Save_DatabaseRefusal_BecomesInvalidOperation()
    {
        _uow.SaveThrows(new DbUpdateException("refused"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateMyProfileAsync(EmployeeId,
            new UserDto.UpdateDTO { FirstName = "Ravi", LastName = "Kumar", Email = "user10@techwave.com" }));
    }

    // ---------------------------------------------------------------- Manager

    [Fact]
    public async Task GetMyTeam_ReturnsOnlyEmployees()
    {
        _uow.AddUser(Build.User(11, "InventoryAdmin", managerId: ManagerId)); // odd data: not an Employee

        var team = await _service.GetMyTeamAsync(ManagerId);

        var member = Assert.Single(team);
        Assert.Equal(EmployeeId, member.UserId);
        Assert.Equal("Mia Lee", member.ManagerName);
    }

    [Fact]
    public async Task GetMyTeam_ByEmployee_Throws()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.GetMyTeamAsync(EmployeeId));
    }

    [Fact]
    public async Task UpdateTeamMember_OwnEmployee_IsUpdated()
    {
        await _service.UpdateTeamMemberAsync(ManagerId, EmployeeId,
            new UserDto.UpdateDTO { FirstName = "Ravindra", LastName = "Kumar", Email = "user10@techwave.com" });

        Assert.Equal("Ravindra", _employee.FirstName);
    }

    [Fact]
    public async Task UpdateTeamMember_SomeoneElsesEmployee_Throws()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.UpdateTeamMemberAsync(6, EmployeeId,
            new UserDto.UpdateDTO { FirstName = "X", LastName = "Y", Email = "user10@techwave.com" }));
    }

    // ---------------------------------------------------------------- Create user

    [Fact]
    public async Task CreateUser_Employee_GetsUsernameManagerAndTemporaryPassword()
    {
        var created = await _service.CreateUserAsync(AdminId, Save("Employee", managerId: ManagerId));

        Assert.Equal("arao", created.Username);
        Assert.Equal(ManagerId, created.ManagerId);
        Assert.Equal("Employee", created.RoleName);
        Assert.True(created.MustChangePassword);
        Assert.True(created.IsActive);
        Assert.Equal(10, created.TemporaryPassword.Length);
        Assert.Contains(created.TemporaryPassword, char.IsUpper);
        Assert.Contains(created.TemporaryPassword, char.IsLower);
        Assert.Contains(created.TemporaryPassword, char.IsDigit);
        Assert.Contains(created.TemporaryPassword, c => !char.IsLetterOrDigit(c));
        var stored = _uow.UserList.Single(u => u.UserId == created.UserId);
        Assert.Equal($"hashed:{created.TemporaryPassword}", stored.PasswordHash);
    }

    [Fact]
    public async Task CreateUser_UsernameTaken_AddsNumber()
    {
        _uow.UserList[2].Username = "arao";
        _uow.AddUser(Build.User(20, "Employee", managerId: ManagerId)).Username = "arao2";

        var created = await _service.CreateUserAsync(AdminId, Save("Employee", managerId: ManagerId));

        Assert.Equal("arao3", created.Username);
    }

    [Fact]
    public async Task CreateUser_UsernameDropsNonLetters()
    {
        var created = await _service.CreateUserAsync(AdminId,
            Save("Employee", ManagerId, first: "Jean", last: "O'Neil-Smith", email: "jean@techwave.com"));

        Assert.Equal("joneilsmith", created.Username);
    }

    [Theory]
    [InlineData("Manager")]
    [InlineData("InventoryAdmin")]
    public async Task CreateUser_ManagerOrInventoryAdmin_ReportsToSystemAdmin(string role)
    {
        var created = await _service.CreateUserAsync(AdminId, Save(role, managerId: 999));

        Assert.Equal(AdminId, created.ManagerId);
    }

    [Fact]
    public async Task CreateUser_SystemAdminRole_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateUserAsync(AdminId, Save("SystemAdmin")));
    }

    [Fact]
    public async Task CreateUser_UnknownRole_Throws()
    {
        var dto = Save("Employee", ManagerId);
        dto.RoleId = 99;

        await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateUserAsync(AdminId, dto));
    }

    [Fact]
    public async Task CreateUser_ByManager_Throws()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _service.CreateUserAsync(ManagerId, Save("Employee", ManagerId)));
    }

    [Fact]
    public async Task CreateUser_EmployeeWithoutManager_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateUserAsync(AdminId, Save("Employee", managerId: null)));

        Assert.Equal("An employee must have a manager.", ex.Message);
    }

    [Fact]
    public async Task CreateUser_EmployeeWithInactiveManager_Throws()
    {
        _manager.IsActive = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateUserAsync(AdminId, Save("Employee", ManagerId)));
    }

    [Fact]
    public async Task CreateUser_EmployeeWithNonManagerAsManager_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateUserAsync(AdminId, Save("Employee", managerId: EmployeeId)));
    }

    [Fact]
    public async Task CreateUser_DuplicateEmail_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateUserAsync(AdminId, Save("Employee", ManagerId, email: "USER10@techwave.com")));
        Assert.Equal(3, _uow.UserList.Count);
    }

    [Fact]
    public async Task CreateUser_NonCompanyEmail_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateUserAsync(AdminId, Save("Employee", ManagerId, email: "anita@gmail.com")));
    }

    // ---------------------------------------------------------------- Update user

    [Fact]
    public async Task UpdateUser_MovesEmployeeToAnotherManager()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId));

        var response = await _service.UpdateUserAsync(AdminId, EmployeeId,
            Save("Employee", managerId: 6, first: "Ravi", last: "Kumar", email: "user10@techwave.com"));

        Assert.Equal(6, _employee.ManagerId);
        Assert.Equal(6, response.ManagerId);
    }

    [Fact]
    public async Task UpdateUser_PromoteEmployeeToManager_ReportsToAdmin()
    {
        await _service.UpdateUserAsync(AdminId, EmployeeId,
            Save("Manager", first: "Ravi", last: "Kumar", email: "user10@techwave.com"));

        Assert.Equal("Manager", _employee.Role.RoleName);
        Assert.Equal(AdminId, _employee.ManagerId);
    }

    [Fact]
    public async Task UpdateUser_SystemAdminCanChangeOwnName()
    {
        await _service.UpdateUserAsync(AdminId, AdminId,
            Save("SystemAdmin", first: "Samuel", last: "Admin", email: "user1@techwave.com"));

        Assert.Equal("Samuel", _admin.FirstName);
        Assert.Null(_admin.ManagerId);
    }

    [Fact]
    public async Task UpdateUser_ChangingSystemAdminRole_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateUserAsync(AdminId, AdminId,
            Save("Manager", email: "user1@techwave.com")));
    }

    [Fact]
    public async Task UpdateUser_MakingSomeoneSystemAdmin_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateUserAsync(AdminId, EmployeeId,
            Save("SystemAdmin", email: "user10@techwave.com")));
    }

    [Fact]
    public async Task UpdateUser_ManagerWithActiveEmployeesLeavingRole_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateUserAsync(AdminId, ManagerId,
            Save("InventoryAdmin", email: "user5@techwave.com")));

        Assert.Contains("still has active employees", ex.Message);
    }

    [Fact]
    public async Task UpdateUser_ManagerWithOnlyInactiveEmployees_CanChangeRole()
    {
        _employee.IsActive = false;

        await _service.UpdateUserAsync(AdminId, ManagerId, Save("InventoryAdmin", email: "user5@techwave.com"));

        Assert.Equal("InventoryAdmin", _manager.Role.RoleName);
    }

    [Fact]
    public async Task UpdateUser_EmployeeAsOwnManager_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateUserAsync(AdminId, EmployeeId,
            Save("Employee", managerId: EmployeeId, email: "user10@techwave.com")));

        Assert.Equal("A user can't be their own manager.", ex.Message);
    }

    [Fact]
    public async Task UpdateUser_Missing_Throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.UpdateUserAsync(AdminId, 404, Save("Employee", ManagerId)));
    }

    // ---------------------------------------------------------------- Deactivate / reactivate

    [Fact]
    public async Task Deactivate_ByAdmin_DeactivatesManagerAndKeepsTeamLink()
    {
        await _service.DeactivateUserAsync(AdminId, ManagerId);

        Assert.False(_manager.IsActive);
        Assert.Equal(ManagerId, _employee.ManagerId);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Deactivate_ByManager_OwnEmployee_IsAllowed()
    {
        await _service.DeactivateUserAsync(ManagerId, EmployeeId);

        Assert.False(_employee.IsActive);
    }

    [Fact]
    public async Task Deactivate_ByManager_OtherTeamEmployee_Throws()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.DeactivateUserAsync(6, EmployeeId));
    }

    [Fact]
    public async Task Deactivate_ByInventoryAdmin_Throws()
    {
        _uow.AddUser(Build.User(2, "InventoryAdmin", managerId: AdminId));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.DeactivateUserAsync(2, EmployeeId));
    }

    [Fact]
    public async Task Deactivate_Self_Throws()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeactivateUserAsync(ManagerId, ManagerId));

        Assert.Equal("You can't deactivate yourself.", ex.Message);
    }

    [Fact]
    public async Task Deactivate_SystemAdmin_Throws()
    {
        _uow.AddUser(Build.User(2, "SystemAdmin"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeactivateUserAsync(2, AdminId));
    }

    [Fact]
    public async Task Deactivate_AlreadyInactive_DoesNotSave()
    {
        _employee.IsActive = false;

        await _service.DeactivateUserAsync(AdminId, EmployeeId);

        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Reactivate_EmployeeWithActiveManager_IsReactivated()
    {
        _employee.IsActive = false;

        await _service.ReactivateUserAsync(AdminId, EmployeeId);

        Assert.True(_employee.IsActive);
    }

    [Fact]
    public async Task Reactivate_EmployeeWithInactiveManager_Throws()
    {
        _employee.IsActive = false;
        _manager.IsActive = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ReactivateUserAsync(AdminId, EmployeeId));
        Assert.False(_employee.IsActive);
    }

    [Fact]
    public async Task Reactivate_Manager_ParksLeftBehindEmployeesOnAdmin()
    {
        _manager.IsActive = false;

        await _service.ReactivateUserAsync(AdminId, ManagerId);

        Assert.True(_manager.IsActive);
        Assert.Equal(AdminId, _employee.ManagerId);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Reactivate_AlreadyActive_DoesNotSave()
    {
        await _service.ReactivateUserAsync(AdminId, EmployeeId);

        _uow.VerifySaved(Times.Never());
    }

    // ---------------------------------------------------------------- Reassign

    [Fact]
    public async Task ReassignTeam_MovesEveryEmployeeAndReturnsCount()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId));
        var second = _uow.AddUser(Build.User(11, "Employee", managerId: ManagerId, active: false));

        var moved = await _service.ReassignTeamAsync(AdminId, ManagerId, 6);

        Assert.Equal(2, moved);
        Assert.Equal(6, _employee.ManagerId);
        Assert.Equal(6, second.ManagerId);
        _uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task ReassignTeam_NobodyToMove_DoesNotSave()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId));

        var moved = await _service.ReassignTeamAsync(AdminId, 6, ManagerId);

        Assert.Equal(0, moved);
        _uow.VerifySaved(Times.Never());
    }

    [Fact]
    public async Task ReassignTeam_SameManager_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ReassignTeamAsync(AdminId, ManagerId, ManagerId));
    }

    [Fact]
    public async Task ReassignTeam_ToInactiveManager_Throws()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId, active: false));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ReassignTeamAsync(AdminId, ManagerId, 6));
    }

    [Fact]
    public async Task AssignManager_Employee_IsMoved()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId));

        var response = await _service.AssignManagerAsync(AdminId, EmployeeId, 6);

        Assert.Equal(6, response.ManagerId);
    }

    [Fact]
    public async Task AssignManager_NonEmployee_Throws()
    {
        _uow.AddUser(Build.User(6, "Manager", managerId: AdminId));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AssignManagerAsync(AdminId, ManagerId, 6));
    }

    // ---------------------------------------------------------------- Queries

    [Fact]
    public async Task GetAllUsers_FiltersByRoleActiveAndSearch()
    {
        _uow.AddUser(Build.User(11, "Employee", managerId: ManagerId, active: false, firstName: "Ravi", lastName: "Shah"));

        var employees = await _service.GetAllUsersAsync(AdminId, roleId: Build.RoleIdOf("Employee"));
        var activeRavis = await _service.GetAllUsersAsync(AdminId, search: " RAVI ", isActive: true);

        Assert.Equal(2, employees.Count);
        Assert.Equal(EmployeeId, Assert.Single(activeRavis).UserId);
    }

    [Fact]
    public async Task GetUserById_ByManager_Throws()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _service.GetUserByIdAsync(ManagerId, EmployeeId));
    }

    [Fact]
    public async Task GetMyProfile_NeverExposesPasswordHash()
    {
        var profile = await _service.GetMyProfileAsync(EmployeeId);

        Assert.Equal("Ravi Kumar", profile.FullName);
        Assert.DoesNotContain(typeof(UserDto.Response).GetProperties(), p => p.Name.Contains("Password", StringComparison.Ordinal)
            && p.Name != nameof(UserDto.Response.MustChangePassword));
    }
}
