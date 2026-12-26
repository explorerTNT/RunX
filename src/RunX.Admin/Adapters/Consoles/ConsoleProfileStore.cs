using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Consoles;

/// <summary>
/// Профили консоли для страницы «Консоли»: читает записи из источника (службы консоли), добавляет
/// ники аккаунтов RunX из хранилища аккаунтов панели и применяет фильтр, порядок и страницы.
/// Присутствие считается по <see cref="ConsolePresence"/> на момент, который передаёт вызывающий.
/// Внешние идентификаторы профиля сюда не приходят, поэтому не могут попасть на страницу.
/// </summary>
public sealed class ConsoleProfileStore(IConsoleProfileSource source, IAccountStore accounts) : IConsoleProfiles
{
    /// <summary>Размер страницы чтения из источника.</summary>
    public const int SourcePageSize = 512;

    /// <inheritdoc />
    public async Task<Page<ConsoleProfile>> SearchAsync(ConsoleQuery query, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(page);

        var filtered = (await ListAsync(cancellationToken))
            .Where(query.Matches)
            .OrderByDescending(profile => profile.ActivityAt)
            .ThenByDescending(profile => profile.CreatedAt)
            .ToArray();
        var items = filtered.Skip(page.Offset).Take(page.Size).ToArray();
        return Page<ConsoleProfile>.Create(items, page, filtered.Length);
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(CancellationToken cancellationToken) => (await ReadAsync(cancellationToken)).Count;

    /// <inheritdoc />
    public async Task<int> CountLinkedAsync(CancellationToken cancellationToken) =>
        (await ReadAsync(cancellationToken)).Count(entry => entry.AccountId is not null);

    /// <inheritdoc />
    public async Task<int> CountOnlineAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        (await ReadAsync(cancellationToken)).Count(entry => IsOnline(entry, now));

    // Записи источника с никами привязанных аккаунтов: ники берутся из хранилища аккаунтов панели,
    // чтобы консоль и аккаунт на страницах назывались одинаково.
    private async Task<List<ConsoleProfile>> ListAsync(CancellationToken cancellationToken)
    {
        var entries = await ReadAsync(cancellationToken);
        var linked = entries.Select(entry => entry.AccountId).OfType<Guid>().Distinct().ToArray();
        var nicknames = await accounts.GetNicknamesAsync(linked, cancellationToken);
        return entries
            .Select(entry => new ConsoleProfile(
                entry.AccountId,
                entry.AccountId is { } id ? nicknames.GetValueOrDefault(id) : null,
                entry.CreatedAt,
                entry.LastSeenAt))
            .ToList();
    }

    // Источник отдаёт страницы; читаем до первой неполной.
    private async Task<List<ConsoleProfileEntry>> ReadAsync(CancellationToken cancellationToken)
    {
        var all = new List<ConsoleProfileEntry>();
        for (var offset = 0; ; offset += SourcePageSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await source.ListAsync(offset, SourcePageSize, cancellationToken);
            all.EnsureCapacity(all.Count + page.Count);
            all.AddRange(page);
            if (page.Count < SourcePageSize)
            {
                return all;
            }
        }
    }

    // То же окно, что у <see cref="ConsolePresence.IsOnline"/>, для записей источника без ника.
    private static bool IsOnline(ConsoleProfileEntry entry, DateTimeOffset now) =>
        entry.LastSeenAt is { } seen && now - seen <= ConsolePresence.OnlineWindow;
}
