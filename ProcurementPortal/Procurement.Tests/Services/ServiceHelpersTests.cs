using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Procurement.Business.Services;
using Procurement.Tests.TestSupport;

namespace Procurement.Tests.Services;

public class ServiceHelpersTests
{
    [Theory]
    [InlineData("  Steel   Pipe ", "Steel Pipe")]
    [InlineData("Steel\tPipe\n", "Steel Pipe")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void CleanText_TrimsAndCollapsesWhitespace(string? input, string expected) =>
        Assert.Equal(expected, ServiceHelpers.CleanText(input));

    [Theory]
    [InlineData("  a  b ", "a b")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void CleanOptional_ReturnsNullWhenEmpty(string? input, string? expected) =>
        Assert.Equal(expected, ServiceHelpers.CleanOptional(input));

    [Fact]
    public void Key_IgnoresCaseAndExtraSpaces() =>
        Assert.Equal(ServiceHelpers.Key("office supplies"), ServiceHelpers.Key("  Office   SUPPLIES "));

    [Fact]
    public void CheckRequired_ReportsEmptyTooLongAndOk()
    {
        Assert.Equal("Name is required.", ServiceHelpers.CheckRequired("", "Name", 5));
        Assert.Equal("Name can't be longer than 5 characters.", ServiceHelpers.CheckRequired("abcdef", "Name", 5));
        Assert.Null(ServiceHelpers.CheckRequired("abcde", "Name", 5));
    }

    [Fact]
    public void CheckOptional_AllowsNullAndReportsTooLong()
    {
        Assert.Null(ServiceHelpers.CheckOptional(null, "Phone", 3));
        Assert.Null(ServiceHelpers.CheckOptional("123", "Phone", 3));
        Assert.Equal("Phone can't be longer than 3 characters.", ServiceHelpers.CheckOptional("1234", "Phone", 3));
    }

    [Fact]
    public void DateRange_IncludesTheWholeEndDay()
    {
        var (from, to) = ServiceHelpers.DateRange(new DateTime(2026, 3, 1, 15, 30, 0), new DateTime(2026, 3, 5, 8, 0, 0));

        Assert.Equal(new DateTime(2026, 3, 1), from);
        Assert.Equal(new DateTime(2026, 3, 6).AddTicks(-1), to);
    }

    [Fact]
    public void DateRange_AllowsOpenEnds()
    {
        Assert.Equal((null, null), ServiceHelpers.DateRange(null, null));
        Assert.Equal(new DateTime(2026, 3, 1), ServiceHelpers.DateRange(new DateTime(2026, 3, 1), null).From);
    }

    [Fact]
    public void DateRange_SameDayIsAllowed()
    {
        var day = new DateTime(2026, 3, 1);
        var (from, to) = ServiceHelpers.DateRange(day, day);
        Assert.True(from < to);
    }

    [Fact]
    public void DateRange_FromAfterTo_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            ServiceHelpers.DateRange(new DateTime(2026, 3, 2), new DateTime(2026, 3, 1)));

    [Theory]
    [InlineData("a@b.com", true)]
    [InlineData("not-an-email", false)]
    [InlineData("a@", false)]
    public void IsValidEmail_ChecksFormat(string email, bool expected) =>
        Assert.Equal(expected, ServiceHelpers.IsValidEmail(email));

    [Fact]
    public void IsUniqueViolation_FalseWithoutSqlException() =>
        Assert.False(ServiceHelpers.IsUniqueViolation(new DbUpdateException("x", new InvalidOperationException())));

    [Fact]
    public void SaveErrorMessage_UnknownError_GivesGenericMessage() =>
        Assert.Equal(
            "The changes could not be saved because of a database error. Please try again.",
            ServiceHelpers.SaveErrorMessage(new DbUpdateException("x")));

    [Fact]
    public async Task TrySaveAsync_Success_ReturnsNull()
    {
        var uow = new FakeUnitOfWork();

        Assert.Null(await ServiceHelpers.TrySaveAsync(uow.Object, NullLogger.Instance));
        uow.VerifySaved(Times.Once());
    }

    [Fact]
    public async Task TrySaveAsync_ConcurrencyConflict_ReturnsReloadMessage()
    {
        var uow = new FakeUnitOfWork();
        uow.SaveThrows(new DbUpdateConcurrencyException("changed"));

        var message = await ServiceHelpers.TrySaveAsync(uow.Object, NullLogger.Instance);

        Assert.Contains("changed by someone else", message);
    }

    [Fact]
    public async Task TrySaveAsync_DatabaseRefusal_ReturnsSafeMessage()
    {
        var uow = new FakeUnitOfWork();
        uow.SaveThrows(new DbUpdateException("refused"));

        var message = await ServiceHelpers.TrySaveAsync(uow.Object, NullLogger.Instance);

        Assert.Contains("database error", message);
    }

    [Fact]
    public async Task TrySaveAsync_OtherErrors_AreNotCaught()
    {
        var uow = new FakeUnitOfWork();
        uow.SaveThrows(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => ServiceHelpers.TrySaveAsync(uow.Object, NullLogger.Instance));
    }

    [Fact]
    public async Task RequireActorAsync_ReturnsActiveUserWithRole()
    {
        var uow = new FakeUnitOfWork();
        var admin = uow.AddUser(Build.User(1, "InventoryAdmin"));

        Assert.Same(admin, await ServiceHelpers.RequireActorAsync(uow.Object, 1, "InventoryAdmin"));
        Assert.Same(admin, await ServiceHelpers.RequireActorAsync(uow.Object, 1));
    }

    [Fact]
    public async Task RequireActorAsync_UnknownUser_Throws()
    {
        var uow = new FakeUnitOfWork();

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            ServiceHelpers.RequireActorAsync(uow.Object, 99));
        Assert.Equal("Your account is not active.", ex.Message);
    }

    [Fact]
    public async Task RequireActorAsync_InactiveUser_Throws()
    {
        var uow = new FakeUnitOfWork();
        uow.AddUser(Build.User(1, "InventoryAdmin", active: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ServiceHelpers.RequireActorAsync(uow.Object, 1));
    }

    [Fact]
    public async Task RequireActorAsync_WrongRole_Throws()
    {
        var uow = new FakeUnitOfWork();
        uow.AddUser(Build.User(1, "Employee"));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            ServiceHelpers.RequireActorAsync(uow.Object, 1, "InventoryAdmin"));
        Assert.Equal("Only a InventoryAdmin can perform this action.", ex.Message);
    }
}
