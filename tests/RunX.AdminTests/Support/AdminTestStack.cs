using RunX.Admin.Adapters.Memory;
using RunX.Admin.Domain;
using RunX.Admin.DomainServices;
using RunX.Admin.Ports;

namespace RunX.AdminTests.Support;

/// <summary>
/// Стек панели с временными хранилищами для проверок команд без веб-сервера:
/// все хранилища, журнал, часы и сервисы домена, собранные как в <c>AddAdmin</c>.
/// </summary>
internal sealed class AdminTestStack
{
    /// <summary>Исполнитель действий в тестах.</summary>
    public static readonly AdminActor Actor = new("tester", "192.0.2.0");

    /// <summary>Часы.</summary>
    public FixedClock Clock { get; } = new();

    /// <summary>Хранилище аккаунтов.</summary>
    public InMemoryAccountStore Accounts { get; } = new();

    /// <summary>Хранилище устройств.</summary>
    public InMemoryDeviceStore Devices { get; } = new();

    /// <summary>Хранилище сессий и билетов.</summary>
    public InMemorySessionStore Sessions { get; } = new();

    /// <summary>Хранилище комнат.</summary>
    public InMemoryRoomStore Rooms { get; } = new();

    /// <summary>Журнал аудита.</summary>
    public InMemoryAuditLog Audit { get; } = new();

    /// <summary>Команды аккаунтов.</summary>
    public AccountCommands AccountCommands => new(Accounts, Sessions, Audit, Clock);

    /// <summary>Команды устройств.</summary>
    public DeviceCommands DeviceCommands => new(Devices, Audit, Clock);

    /// <summary>Команды сессий и билетов.</summary>
    public SessionCommands SessionCommands => new(Sessions, Audit, Clock);

    /// <summary>Команды комнат.</summary>
    public RoomCommands RoomCommands => new(Rooms, Audit, Clock);

    /// <summary>Добавляет аккаунт с синтетическим ником.</summary>
    public async Task<Account> AddAccountAsync(string nickname = "Игрок", bool blocked = false, AccountRole role = AccountRole.User)
    {
        var account = new Account(Guid.NewGuid(), nickname, role, blocked, Clock.UtcNow, Clock.UtcNow);
        await Accounts.UpsertAsync(account, CancellationToken.None);
        return account;
    }

    /// <summary>Добавляет устройство владельца.</summary>
    public async Task<Device> AddDeviceAsync(Guid ownerId, bool revoked = false)
    {
        var device = new Device(Guid.NewGuid(), ownerId, Clock.UtcNow, revoked ? Clock.UtcNow.AddHours(1) : null);
        await Devices.UpsertAsync(device, CancellationToken.None);
        return device;
    }

    /// <summary>Добавляет сессию или билет владельца.</summary>
    public async Task<Session> AddSessionAsync(Guid ownerId, SessionKind kind = SessionKind.Session, bool revoked = false)
    {
        var session = new Session(Guid.NewGuid(), ownerId, kind, Clock.UtcNow.AddHours(2), revoked ? Clock.UtcNow.AddHours(3) : null);
        await Sessions.UpsertAsync(session, CancellationToken.None);
        return session;
    }

    /// <summary>Добавляет комнату.</summary>
    public async Task<Room> AddRoomAsync(bool closed = false, int players = 2)
    {
        var room = new Room(Guid.NewGuid(), "Super Smash Bros. Ultimate", players, Clock.UtcNow, closed ? Clock.UtcNow.AddHours(4) : null);
        await Rooms.UpsertAsync(room, CancellationToken.None);
        return room;
    }

    /// <summary>Все записи журнала, от новых к старым.</summary>
    public async Task<IReadOnlyList<AuditEntry>> AuditEntriesAsync() =>
        (await Audit.QueryAsync(new AuditFilter(), new PageRequest(1, PageRequest.MaxSize), CancellationToken.None)).Items;
}
