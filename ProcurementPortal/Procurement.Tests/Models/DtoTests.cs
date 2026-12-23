using Procurement.Models.DTOs;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Models;

public class PageQueryTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(3, 3)]
    public void SafePage_IsAtLeastOne(int page, int expected) =>
        Assert.Equal(expected, new PageQuery(page).SafePage);

    [Theory]
    [InlineData(0, PageQuery.DefaultPageSize)]
    [InlineData(-1, PageQuery.DefaultPageSize)]
    [InlineData(25, 25)]
    [InlineData(1000, PageQuery.MaxPageSize)]
    public void SafePageSize_IsKeptInRange(int size, int expected) =>
        Assert.Equal(expected, new PageQuery(1, size).SafePageSize);

    [Fact]
    public void Skip_UsesSafeValues()
    {
        Assert.Equal(40, new PageQuery(3, 20).Skip);
        Assert.Equal(0, new PageQuery(0, 0).Skip);
    }
}

public class PagedResultTests
{
    [Theory]
    [InlineData(0, 10, 1)]
    [InlineData(10, 10, 1)]
    [InlineData(11, 10, 2)]
    [InlineData(95, 10, 10)]
    public void TotalPages_RoundsUpAndIsAtLeastOne(int total, int size, int expected) =>
        Assert.Equal(expected, new PagedResult<int> { TotalCount = total, PageSize = size }.TotalPages);

    [Fact]
    public void Map_ConvertsItemsAndKeepsPaging()
    {
        var page = new PagedResult<int> { Items = new() { 1, 2 }, Page = 2, PageSize = 2, TotalCount = 5 };

        var mapped = page.Map(i => $"#{i}");

        Assert.Equal(new[] { "#1", "#2" }, mapped.Items);
        Assert.Equal(2, mapped.Page);
        Assert.Equal(2, mapped.PageSize);
        Assert.Equal(5, mapped.TotalCount);
    }
}

public class ServiceResultTests
{
    [Fact]
    public void Ok_IsSuccessWithoutError()
    {
        var result = ServiceResult.Ok("done");
        Assert.True(result.Success);
        Assert.Null(result.Error);
        Assert.Equal("done", result.Message);
    }

    [Fact]
    public void Factories_SetTheMatchingError()
    {
        Assert.Equal(ServiceErrors.Validation, ServiceResult.Fail("x").Error);
        Assert.Equal(ServiceErrors.NotFound, ServiceResult.NotFound("x").Error);
        Assert.Equal(ServiceErrors.Conflict, ServiceResult.Conflict("x").Error);
        Assert.Equal(ServiceErrors.Forbidden, ServiceResult.Forbidden("x").Error);
        Assert.False(ServiceResult.Fail("x").Success);
    }

    [Fact]
    public void Generic_Ok_CarriesData()
    {
        var result = ServiceResult<int>.Ok(42, "created");
        Assert.True(result.Success);
        Assert.Equal(42, result.Data);
    }

    [Fact]
    public void Generic_From_CopiesFailure()
    {
        var result = ServiceResult<int>.From(ServiceResult.Conflict("taken"));

        Assert.False(result.Success);
        Assert.Equal(ServiceErrors.Conflict, result.Error);
        Assert.Equal("taken", result.Message);
        Assert.Equal(0, result.Data);
    }
}

public class UserResponseTests
{
    [Fact]
    public void From_MapsFieldsAndManagerName()
    {
        var manager = Build.User(5, "Manager", managerId: 1, firstName: "Mia", lastName: "Lee");
        var employee = Build.User(10, "Employee", managerId: 5);
        employee.Manager = manager;

        var response = UserDto.Response.From(employee);

        Assert.Equal(10, response.UserId);
        Assert.Equal("Employee", response.RoleName);
        Assert.Equal("Mia Lee", response.ManagerName);
        Assert.False(response.NeedsManager);
    }

    [Fact]
    public void From_EmployeeWithInactiveManager_NeedsManager()
    {
        var employee = Build.User(10, "Employee", managerId: 5);
        employee.Manager = Build.User(5, "Manager", managerId: 1, active: false);

        var response = UserDto.Response.From(employee);

        Assert.True(response.NeedsManager);
        Assert.NotNull(response.ManagerName);
    }

    [Fact]
    public void From_EmployeeParkedOnSystemAdmin_NeedsManagerWithNoName()
    {
        var employee = Build.User(10, "Employee", managerId: 1);
        employee.Manager = Build.User(1, "SystemAdmin", managerId: null);

        var response = UserDto.Response.From(employee);

        Assert.True(response.NeedsManager);
        Assert.Null(response.ManagerName);
    }

    [Fact]
    public void From_ManagerReportingToSystemAdmin_DoesNotNeedManager()
    {
        var manager = Build.User(5, "Manager", managerId: 1);
        manager.Manager = Build.User(1, "SystemAdmin");

        Assert.False(UserDto.Response.From(manager).NeedsManager);
    }
}
