using RunX.Devices.Adapters;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Каталог сессий устройств поверх настоящих Identity: действующая сессия аккаунта проходит
/// со своим видом, чужая и отозванная не проходит.
/// </summary>
public class DevicesSessionDirectoryTests
{
    [Fact]
    public async Task FindActiveAsync_ActiveSessionOfAccount_IsPassedThroughWithKind()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.User, CancellationToken.None);
        var directory = new IdentitySessionDirectory(context.Services.SessionDirectory);

        var entry = await directory.FindActiveAsync(account.Id, issued.SessionId, CancellationToken.None);

        Assert.NotNull(entry);
        Assert.Equal(issued.SessionId, entry!.SessionId);
        Assert.Equal(account.Id, entry.AccountId);
        Assert.Equal(SessionKind.User, entry.Kind);
    }

    [Fact]
    public async Task FindActiveAsync_DeviceSession_KeepsDeviceKind()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.Device, CancellationToken.None);
        var directory = new IdentitySessionDirectory(context.Services.SessionDirectory);

        var entry = await directory.FindActiveAsync(account.Id, issued.SessionId, CancellationToken.None);

        Assert.NotNull(entry);
        Assert.Equal(SessionKind.Device, entry!.Kind);
    }

    [Fact]
    public async Task FindActiveAsync_OtherAccountOrRevoked_ReturnsNull()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var other = await context.RegisterAsync("Player_Two");
        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.User, CancellationToken.None);
        var directory = new IdentitySessionDirectory(context.Services.SessionDirectory);

        Assert.Null(await directory.FindActiveAsync(other.Id, issued.SessionId, CancellationToken.None));

        await context.Services.SessionRevocation.RevokeAsync(account.Id, issued.SessionId, CancellationToken.None);

        Assert.Null(await directory.FindActiveAsync(account.Id, issued.SessionId, CancellationToken.None));
    }
}
