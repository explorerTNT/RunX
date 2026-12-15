using RunX.Admin.Adapters.Memory;
using RunX.Admin.Domain;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки временного журнала аудита в памяти: запись, чтение с фильтрами и пагинацией,
/// порядок от новых к старым, предел размера и потокобезопасность.
/// </summary>
public sealed class InMemoryAuditLogTests
{
    private static readonly AdminActor Actor = new("owner", "192.0.2.0");

    private readonly InMemoryAuditLog _log = new();

    [Fact]
    public async Task Record_AssignsSequentialNumbersAndStoresEntry()
    {
        var time = FixedClock.StartUtcNow;

        await _log.RecordAsync(AuditEntry.Pending(time, Actor, AdminActions.Login, AuditTarget.Admin, "owner", null), CancellationToken.None);
        await _log.RecordAsync(AuditEntry.Pending(time.AddMinutes(1), Actor, AdminActions.BlockAccount, AuditTarget.Account, Guid.NewGuid().ToString("D"), null), CancellationToken.None);

        var entries = await _log.QueryAsync(new AuditFilter(), new PageRequest(), CancellationToken.None);
        Assert.Equal(2, entries.Info.TotalItems);
        Assert.Equal(2, entries.Items[0].Id);
        Assert.Equal(1, entries.Items[1].Id);
        Assert.Equal(AdminActions.BlockAccount, entries.Items[0].Action);
        Assert.Equal("192.0.2.0", entries.Items[0].IpPrefix);
    }

    [Fact]
    public async Task Query_ReturnsNewestFirstAndFilters()
    {
        var time = FixedClock.StartUtcNow;
        await _log.RecordAsync(AuditEntry.Pending(time, new AdminActor("owner", "192.0.2.0"), AdminActions.Login, AuditTarget.Admin, "owner", null), CancellationToken.None);
        await _log.RecordAsync(AuditEntry.Pending(time.AddHours(1), new AdminActor("helper", "198.51.100.0"), AdminActions.CloseRoom, AuditTarget.Room, Guid.NewGuid().ToString("D"), null), CancellationToken.None);
        await _log.RecordAsync(AuditEntry.Pending(time.AddDays(1), new AdminActor("owner", "192.0.2.0"), AdminActions.RevokeDevice, AuditTarget.Device, Guid.NewGuid().ToString("D"), null), CancellationToken.None);

        var all = await _log.QueryAsync(new AuditFilter(), new PageRequest(), CancellationToken.None);
        Assert.Equal([AdminActions.RevokeDevice, AdminActions.CloseRoom, AdminActions.Login], all.Items.Select(entry => entry.Action).ToArray());

        var byOwner = await _log.QueryAsync(new AuditFilter(AdminName: "OWNER"), new PageRequest(), CancellationToken.None);
        Assert.Equal(2, byOwner.Info.TotalItems);

        var byAction = await _log.QueryAsync(new AuditFilter(Action: AdminActions.CloseRoom), new PageRequest(), CancellationToken.None);
        Assert.Single(byAction.Items);
        Assert.Equal("helper", byAction.Items[0].AdminName);

        var sameDay = await _log.QueryAsync(new AuditFilter(From: DateOnly.FromDateTime(time.UtcDateTime), To: DateOnly.FromDateTime(time.UtcDateTime)), new PageRequest(), CancellationToken.None);
        Assert.Equal(2, sameDay.Info.TotalItems);
        Assert.DoesNotContain(sameDay.Items, entry => entry.Action == AdminActions.RevokeDevice);

        var empty = await _log.QueryAsync(new AuditFilter(From: DateOnly.FromDateTime(time.AddDays(10).UtcDateTime)), new PageRequest(), CancellationToken.None);
        Assert.Empty(empty.Items);
        Assert.Equal(1, empty.Info.Number);
    }

    [Fact]
    public async Task Query_Paginates()
    {
        for (var index = 0; index < 7; index++)
        {
            await _log.RecordAsync(AuditEntry.Pending(FixedClock.StartUtcNow, Actor, AdminActions.Login, AuditTarget.Admin, "owner", null), CancellationToken.None);
        }

        var second = await _log.QueryAsync(new AuditFilter(), new PageRequest(2, 3), CancellationToken.None);
        Assert.Equal(3, second.Items.Count);
        Assert.Equal(3, second.Info.TotalPages);
        Assert.True(second.Info.HasPrevious);
        Assert.True(second.Info.HasNext);
        Assert.Equal(4, second.Items[0].Id);

        var last = await _log.QueryAsync(new AuditFilter(), new PageRequest(3, 3), CancellationToken.None);
        Assert.Single(last.Items);
        Assert.False(last.Info.HasNext);
    }

    [Fact]
    public async Task Record_KeepsOnlyMostRecentEntries()
    {
        for (var index = 0; index < InMemoryAuditLog.MaxEntries + 25; index++)
        {
            await _log.RecordAsync(AuditEntry.Pending(FixedClock.StartUtcNow, Actor, AdminActions.Login, AuditTarget.Admin, "owner", null), CancellationToken.None);
        }

        var page = await _log.QueryAsync(new AuditFilter(), new PageRequest(1, 1), CancellationToken.None);
        Assert.Equal(InMemoryAuditLog.MaxEntries, page.Info.TotalItems);
        Assert.Equal(InMemoryAuditLog.MaxEntries + 25, page.Items[0].Id);
    }

    [Fact]
    public async Task Record_ConcurrentWritesAreAllKept()
    {
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            for (var index = 0; index < 200; index++)
            {
                await _log.RecordAsync(AuditEntry.Pending(FixedClock.StartUtcNow, Actor, AdminActions.Login, AuditTarget.Admin, "owner", null), CancellationToken.None);
            }
        }));

        await Task.WhenAll(tasks);

        var page = await _log.QueryAsync(new AuditFilter(), new PageRequest(1, PageRequest.MaxSize), CancellationToken.None);
        Assert.Equal(1_600, page.Info.TotalItems);
        Assert.Equal(1_600, page.Items.Max(entry => entry.Id));
    }

    [Fact]
    public async Task Record_RejectsNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _log.RecordAsync(null!, CancellationToken.None));
    }
}
