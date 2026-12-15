using RunX.Admin.Domain;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки команд устройств и сессий на временных хранилищах: отзыв, отказы для повторного
/// отзыва и неизвестных записей, списки по виду и запись в аудит.
/// </summary>
public sealed class DeviceAndSessionCommandsTests
{
    private static readonly AdminActor Actor = AdminTestStack.Actor;

    [Fact]
    public async Task RevokeDevice_MarksRevokedAndAudits()
    {
        var stack = new AdminTestStack();
        var owner = await stack.AddAccountAsync();
        var device = await stack.AddDeviceAsync(owner.Id);
        stack.Clock.Advance(TimeSpan.FromHours(1));

        var result = await stack.DeviceCommands.RevokeAsync(device.Id, Actor, CancellationToken.None);

        Assert.True(result.IsApplied);
        var revoked = await stack.Devices.GetAsync(device.Id, CancellationToken.None);
        Assert.True(revoked!.IsRevoked);
        Assert.Equal(stack.Clock.UtcNow, revoked.RevokedAt);
        var audit = Assert.Single(await stack.AuditEntriesAsync());
        Assert.Equal(AdminActions.RevokeDevice, audit.Action);
        Assert.Equal(AuditTarget.Device, audit.TargetType);
        Assert.Contains(owner.Id.ToString("D"), audit.Details, StringComparison.Ordinal);

        Assert.Equal(CommandStatus.InvalidState, (await stack.DeviceCommands.RevokeAsync(device.Id, Actor, CancellationToken.None)).Status);
        Assert.Equal(CommandStatus.NotFound, (await stack.DeviceCommands.RevokeAsync(Guid.NewGuid(), Actor, CancellationToken.None)).Status);
        Assert.Single(await stack.AuditEntriesAsync());
    }

    [Fact]
    public async Task ListDevices_ReturnsPageNewestFirst()
    {
        var stack = new AdminTestStack();
        var owner = await stack.AddAccountAsync();
        var older = await stack.AddDeviceAsync(owner.Id);
        stack.Clock.Advance(TimeSpan.FromMinutes(5));
        var newer = await stack.AddDeviceAsync(owner.Id);

        var page = await stack.DeviceCommands.ListAsync(new PageRequest(1, 1), CancellationToken.None);

        Assert.Equal(newer.Id, Assert.Single(page.Items).Id);
        Assert.Equal(2, page.Info.TotalItems);
        Assert.Equal(0, await stack.Devices.CountRevokedAsync(CancellationToken.None));
        Assert.Equal(2, await stack.Devices.CountAsync(CancellationToken.None));
        Assert.NotEqual(older.Id, newer.Id);
    }

    [Fact]
    public async Task RevokeSession_RecordsExactActionByKind()
    {
        var stack = new AdminTestStack();
        var owner = await stack.AddAccountAsync();
        var session = await stack.AddSessionAsync(owner.Id, SessionKind.Session);
        var ticket = await stack.AddSessionAsync(owner.Id, SessionKind.Ticket);

        Assert.True((await stack.SessionCommands.RevokeAsync(session.Id, Actor, CancellationToken.None)).IsApplied);
        Assert.True((await stack.SessionCommands.RevokeAsync(ticket.Id, Actor, CancellationToken.None)).IsApplied);

        var audit = await stack.AuditEntriesAsync();
        Assert.Equal(2, audit.Count);
        Assert.Equal(AdminActions.RevokeTicket, audit[0].Action);
        Assert.Equal(AuditTarget.Ticket, audit[0].TargetType);
        Assert.Equal(AdminActions.RevokeSession, audit[1].Action);
        Assert.Equal(AuditTarget.Session, audit[1].TargetType);

        var again = await stack.SessionCommands.RevokeAsync(ticket.Id, Actor, CancellationToken.None);
        Assert.Equal(CommandStatus.InvalidState, again.Status);
        Assert.Contains("Билет", again.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListSessions_SeparatesSessionsFromTickets()
    {
        var stack = new AdminTestStack();
        var owner = await stack.AddAccountAsync();
        await stack.AddSessionAsync(owner.Id, SessionKind.Session);
        await stack.AddSessionAsync(owner.Id, SessionKind.Session, revoked: true);
        await stack.AddSessionAsync(owner.Id, SessionKind.Ticket);

        var sessions = await stack.SessionCommands.ListAsync(SessionKind.Session, new PageRequest(), CancellationToken.None);
        var tickets = await stack.SessionCommands.ListAsync(SessionKind.Ticket, new PageRequest(), CancellationToken.None);

        Assert.Equal(2, sessions.Info.TotalItems);
        Assert.Equal(1, tickets.Info.TotalItems);
        Assert.Equal(1, await stack.Sessions.CountActiveAsync(SessionKind.Session, owner.Id, CancellationToken.None));
        Assert.Equal(1, await stack.Sessions.CountActiveAsync(SessionKind.Ticket, null, CancellationToken.None));
    }

    [Fact]
    public async Task RoomClose_MarksClosedAndAudits()
    {
        var stack = new AdminTestStack();
        var room = await stack.AddRoomAsync(players: 3);

        var result = await stack.RoomCommands.CloseAsync(room.Id, Actor, CancellationToken.None);

        Assert.True(result.IsApplied);
        Assert.True((await stack.Rooms.GetAsync(room.Id, CancellationToken.None))!.IsClosed);
        var audit = Assert.Single(await stack.AuditEntriesAsync());
        Assert.Equal(AdminActions.CloseRoom, audit.Action);
        Assert.Contains("3", audit.Details, StringComparison.Ordinal);
        Assert.Equal(0, await stack.Rooms.CountOpenAsync(CancellationToken.None));

        Assert.Equal(CommandStatus.InvalidState, (await stack.RoomCommands.CloseAsync(room.Id, Actor, CancellationToken.None)).Status);
        Assert.Equal(CommandStatus.NotFound, (await stack.RoomCommands.CloseAsync(Guid.NewGuid(), Actor, CancellationToken.None)).Status);
    }
}
