using RunX.Admin.Domain;
using RunX.AdminTests.Support;
using static RunX.AdminTests.Support.AdminTestStack;

namespace RunX.AdminTests;

/// <summary>
/// Проверки команд аккаунтов на временных хранилищах: блокировка с отзывом сессий,
/// разблокировка, смена роли, отказы для повторных действий и запись каждого изменения в аудит.
/// </summary>
public sealed class AccountCommandsTests
{
    private static readonly AdminActor Actor = AdminTestStack.Actor;

    [Fact]
    public async Task Block_MarksAccountRevokesSessionsAndTicketsAndAudits()
    {
        var stack = new AdminTestStack();
        var account = await stack.AddAccountAsync();
        var session = await stack.AddSessionAsync(account.Id, SessionKind.Session);
        var ticket = await stack.AddSessionAsync(account.Id, SessionKind.Ticket);
        var other = await stack.AddSessionAsync(Guid.NewGuid(), SessionKind.Session);
        stack.Clock.Advance(TimeSpan.FromMinutes(10));

        var result = await stack.AccountCommands.BlockAsync(account.Id, Actor, CancellationToken.None);

        Assert.True(result.IsApplied);
        var blocked = await stack.Accounts.GetAsync(account.Id, CancellationToken.None);
        Assert.True(blocked!.IsBlocked);
        Assert.Equal(stack.Clock.UtcNow, blocked.UpdatedAt);
        Assert.True((await stack.Sessions.GetAsync(session.Id, CancellationToken.None))!.IsRevoked);
        Assert.True((await stack.Sessions.GetAsync(ticket.Id, CancellationToken.None))!.IsRevoked);
        Assert.False((await stack.Sessions.GetAsync(other.Id, CancellationToken.None))!.IsRevoked);

        var audit = Assert.Single(await stack.AuditEntriesAsync());
        Assert.Equal(AdminActions.BlockAccount, audit.Action);
        Assert.Equal(AuditTarget.Account, audit.TargetType);
        Assert.Equal(account.Id.ToString("D"), audit.TargetId);
        Assert.Equal("tester", audit.AdminName);
        Assert.Equal("192.0.2.0", audit.IpPrefix);
        Assert.Equal(stack.Clock.UtcNow, audit.OccurredAt);
        Assert.Contains("1", audit.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Block_RejectsUnknownAndAlreadyBlockedAccounts()
    {
        var stack = new AdminTestStack();
        var account = await stack.AddAccountAsync();

        Assert.Equal(CommandStatus.NotFound, (await stack.AccountCommands.BlockAsync(Guid.NewGuid(), Actor, CancellationToken.None)).Status);

        await stack.AccountCommands.BlockAsync(account.Id, Actor, CancellationToken.None);
        var again = await stack.AccountCommands.BlockAsync(account.Id, Actor, CancellationToken.None);

        Assert.Equal(CommandStatus.InvalidState, again.Status);
        Assert.Single(await stack.AuditEntriesAsync());
    }

    [Fact]
    public async Task Unblock_ClearsFlagAndAudits()
    {
        var stack = new AdminTestStack();
        var account = await stack.AddAccountAsync(blocked: true);

        var result = await stack.AccountCommands.UnblockAsync(account.Id, Actor, CancellationToken.None);

        Assert.True(result.IsApplied);
        Assert.False((await stack.Accounts.GetAsync(account.Id, CancellationToken.None))!.IsBlocked);
        var audit = Assert.Single(await stack.AuditEntriesAsync());
        Assert.Equal(AdminActions.UnblockAccount, audit.Action);

        var again = await stack.AccountCommands.UnblockAsync(account.Id, Actor, CancellationToken.None);
        Assert.Equal(CommandStatus.InvalidState, again.Status);
    }

    [Fact]
    public async Task ChangeRole_UpdatesRoleAndAuditsOldAndNew()
    {
        var stack = new AdminTestStack();
        var account = await stack.AddAccountAsync();

        var result = await stack.AccountCommands.ChangeRoleAsync(account.Id, AccountRole.Moderator, Actor, CancellationToken.None);

        Assert.True(result.IsApplied);
        Assert.Equal(AccountRole.Moderator, (await stack.Accounts.GetAsync(account.Id, CancellationToken.None))!.Role);
        var audit = Assert.Single(await stack.AuditEntriesAsync());
        Assert.Equal(AdminActions.ChangeAccountRole, audit.Action);
        Assert.Contains("User", audit.Details, StringComparison.Ordinal);
        Assert.Contains("Moderator", audit.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangeRole_RejectsUnknownAndSameRole()
    {
        var stack = new AdminTestStack();
        var account = await stack.AddAccountAsync(role: AccountRole.Moderator);

        Assert.Equal(CommandStatus.InvalidState, (await stack.AccountCommands.ChangeRoleAsync(account.Id, (AccountRole)42, Actor, CancellationToken.None)).Status);
        Assert.Equal(CommandStatus.InvalidState, (await stack.AccountCommands.ChangeRoleAsync(account.Id, AccountRole.Moderator, Actor, CancellationToken.None)).Status);
        Assert.Equal(CommandStatus.NotFound, (await stack.AccountCommands.ChangeRoleAsync(Guid.NewGuid(), AccountRole.User, Actor, CancellationToken.None)).Status);
        Assert.Empty(await stack.AuditEntriesAsync());
    }
}
