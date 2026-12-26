using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// Вымышленные данные для демо-режима <c>Admin:DemoMode=true</c>. Загружаются только когда
/// режим включён. Все ники синтетические, идентификаторы случайные, к реальным людям
/// и устройствам данные отношения не имеют.
/// </summary>
public static class DemoDataSeeder
{
    /// <summary>Имя администратора в вымышленных записях аудита.</summary>
    public const string DemoAdminName = "owner";

    /// <summary>Минимизированный адрес в вымышленных записях аудита.</summary>
    public const string DemoIpPrefix = "203.0.113.0";

    private const int AccountCount = 40;
    private const string Game = "Super Smash Bros. Ultimate";

    private static readonly string[] Nicknames =
    [
        "Лис", "Сова", "Волк", "Кит", "Ёж", "Рысь", "Панда", "Тигр", "Выдра", "Манул",
        "Хорёк", "Бобёр", "Сурикат", "Аксолотль", "Капибара", "Нарвал", "Тукан", "Гриф", "Пломба", "Кабачок",
    ];

    /// <summary>Заполняет временные хранилища демо-данными. Вызывается один раз при старте.</summary>
    public static async Task SeedAsync(
        IAccountStore accounts,
        IDeviceStore devices,
        ISessionStore sessions,
        IRoomStore rooms,
        InMemoryConsoleProfileSource consoles,
        IAuditLog audit,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(consoles);
        ArgumentNullException.ThrowIfNull(audit);

        var random = new Random(20261215);
        var owners = new List<Account>();
        for (var index = 0; index < AccountCount; index++)
        {
            var nickname = index < Nicknames.Length ? Nicknames[index] : $"Игрок{index + 1:d2}";
            var createdAt = now - TimeSpan.FromDays(AccountCount - index) - TimeSpan.FromHours(random.Next(0, 24));
            var account = new Account(
                Guid.NewGuid(),
                nickname,
                index % 13 == 0 ? AccountRole.Moderator : AccountRole.User,
                index % 9 == 4,
                createdAt,
                createdAt);
            owners.Add(account);
            await accounts.UpsertAsync(account, cancellationToken);
        }

        await SeedDevicesAsync(owners, devices, now, random, cancellationToken);
        await SeedSessionsAsync(owners, sessions, now, random, cancellationToken);
        await SeedRoomsAsync(rooms, now, random, cancellationToken);
        SeedConsoles(owners, consoles, now);
        await SeedAuditAsync(audit, owners, now, cancellationToken);
    }

    // Профили консоли: у части демо-аккаунтов есть привязанная консоль, несколько обращались недавно,
    // и есть временные профили без привязки, как после прерванной попытки привязки.
    private static void SeedConsoles(List<Account> owners, InMemoryConsoleProfileSource consoles, DateTimeOffset now)
    {
        for (var index = 0; index < 15; index++)
        {
            var owner = owners[index * 2];
            var lastSeen = index switch
            {
                < 3 => now - TimeSpan.FromSeconds(30 * (index + 1)),
                < 7 => now - TimeSpan.FromHours(2 + index),
                _ => (DateTimeOffset?)null,
            };
            consoles.Add(new ConsoleProfileEntry(owner.Id, owner.CreatedAt + TimeSpan.FromHours(1), lastSeen));
        }

        for (var index = 0; index < 3; index++)
        {
            consoles.Add(new ConsoleProfileEntry(null, now - TimeSpan.FromDays(index + 2), now - TimeSpan.FromDays(index + 1)));
        }
    }

    private static async Task SeedDevicesAsync(
        List<Account> owners,
        IDeviceStore devices,
        DateTimeOffset now,
        Random random,
        CancellationToken cancellationToken)
    {
        foreach (var owner in owners)
        {
            var count = random.Next(1, 3);
            for (var index = 0; index < count; index++)
            {
                var createdAt = owner.CreatedAt + TimeSpan.FromDays(random.Next(0, 20));
                var revoked = random.NextDouble() < 0.15;
                var device = new Device(
                    Guid.NewGuid(),
                    owner.Id,
                    createdAt,
                    revoked ? createdAt + TimeSpan.FromDays(random.Next(1, 10)) : null);
                await devices.UpsertAsync(device, cancellationToken);
            }
        }
    }

    private static async Task SeedSessionsAsync(
        List<Account> owners,
        ISessionStore sessions,
        DateTimeOffset now,
        Random random,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < 23; index++)
        {
            var kind = index < 14 ? SessionKind.Session : SessionKind.Ticket;
            var revoked = kind == SessionKind.Session ? index < 3 : index < 16;
            var issuedAt = now - TimeSpan.FromHours(random.Next(1, 48));
            var session = new Session(
                Guid.NewGuid(),
                owners[random.Next(owners.Count)].Id,
                kind,
                issuedAt,
                revoked ? issuedAt + TimeSpan.FromHours(random.Next(1, 6)) : null);
            await sessions.UpsertAsync(session, cancellationToken);
        }
    }

    private static async Task SeedRoomsAsync(
        IRoomStore rooms,
        DateTimeOffset now,
        Random random,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < 7; index++)
        {
            var createdAt = now - TimeSpan.FromMinutes(random.Next(5, 300));
            var closed = index >= 5;
            var room = new Room(
                Guid.NewGuid(),
                Game,
                closed ? 0 : random.Next(1, 9),
                createdAt,
                closed ? createdAt + TimeSpan.FromMinutes(random.Next(10, 90)) : null);
            await rooms.UpsertAsync(room, cancellationToken);
        }
    }

    private static async Task SeedAuditAsync(
        IAuditLog audit,
        List<Account> owners,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var actor = new AdminActor(DemoAdminName, DemoIpPrefix);
        var samples = new (string Action, string TargetType, string? Details)[]
        {
            (AdminActions.Login, AuditTarget.Admin, "Вход по паролю."),
            (AdminActions.BlockAccount, AuditTarget.Account, "Отозвано сессий: 2, билетов: 1."),
            (AdminActions.CloseRoom, AuditTarget.Room, $"Игра: {Game}, игроков: 3."),
            (AdminActions.RevokeDevice, AuditTarget.Device, $"Владелец: {owners[3].Id:D}."),
            (AdminActions.ChangeAccountRole, AuditTarget.Account, "Роль: User -> Moderator."),
            (AdminActions.RevokeTicket, AuditTarget.Ticket, $"Владелец: {owners[7].Id:D}."),
            (AdminActions.UnblockAccount, AuditTarget.Account, null),
            (AdminActions.RevokeSession, AuditTarget.Session, $"Владелец: {owners[11].Id:D}."),
        };

        for (var index = 0; index < 12; index++)
        {
            var sample = samples[index % samples.Length];
            var target = sample.TargetType == AuditTarget.Account ? owners[index * 3 % owners.Count].Id : Guid.NewGuid();
            await audit.RecordAsync(
                AuditEntry.Pending(now - TimeSpan.FromHours(index * 5 + 1), actor, sample.Action, sample.TargetType, target.ToString("D"), sample.Details),
                cancellationToken);
        }
    }
}
