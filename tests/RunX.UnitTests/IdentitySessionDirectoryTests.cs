using RunX.Identity.Domain;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Каталог сессий для других модулей: находит только действующую сессию своего аккаунта,
/// чужую, неизвестную, отозванную и истёкшую сессию не раскрывает.
/// </summary>
public class IdentitySessionDirectoryTests
{
    [Fact]
    public async Task FindActiveAsync_ReturnsSessionOfAccount()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.User, CancellationToken.None);

        var entry = await context.Services.SessionDirectory.FindActiveAsync(account.Id, issued.SessionId, CancellationToken.None);

        Assert.NotNull(entry);
        Assert.Equal(account.Id, entry!.AccountId);
        Assert.Equal(issued.SessionId, entry.SessionId);
        Assert.Equal(SessionKind.User, entry.Kind);
        Assert.Equal(issued.ExpiresAt, entry.ExpiresAt);
    }

    [Fact]
    public async Task FindActiveAsync_KeepsDeviceKind()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.Device, CancellationToken.None);

        var entry = await context.Services.SessionDirectory.FindActiveAsync(account.Id, issued.SessionId, CancellationToken.None);

        Assert.NotNull(entry);
        Assert.Equal(SessionKind.Device, entry!.Kind);
    }

    [Fact]
    public async Task FindActiveAsync_OtherAccountOrUnknown_ReturnsNull()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var other = await context.RegisterAsync("Player_Two");
        var issued = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.User, CancellationToken.None);
        var directory = context.Services.SessionDirectory;

        Assert.Null(await directory.FindActiveAsync(other.Id, issued.SessionId, CancellationToken.None));
        Assert.Null(await directory.FindActiveAsync(account.Id, issued.SessionId + 1, CancellationToken.None));
        Assert.Null(await directory.FindActiveAsync(account.Id, 0, CancellationToken.None));
        Assert.Null(await directory.FindActiveAsync(AccountId.None, issued.SessionId, CancellationToken.None));
    }

    [Fact]
    public async Task FindActiveAsync_RevokedOrExpired_ReturnsNull()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player_One");
        var first = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.User, CancellationToken.None);
        var second = await context.Services.SessionIssuer.IssueAsync(account.Id, SessionKind.User, CancellationToken.None);
        var directory = context.Services.SessionDirectory;

        await context.Services.SessionRevocation.RevokeAsync(account.Id, first.SessionId, CancellationToken.None);

        Assert.Null(await directory.FindActiveAsync(account.Id, first.SessionId, CancellationToken.None));
        Assert.NotNull(await directory.FindActiveAsync(account.Id, second.SessionId, CancellationToken.None));

        context.Clock.Advance(second.ExpiresAt - context.Clock.UtcNow);
        Assert.Null(await directory.FindActiveAsync(account.Id, second.SessionId, CancellationToken.None));
    }
}
