using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>Порт чтения профилей консоли для страницы «Консоли» и счётчиков обзора.</summary>
public interface IConsoleProfiles
{
    /// <summary>Ищет профили по фильтру и возвращает страницу списка, от недавних обращений к давним.</summary>
    Task<Page<ConsoleProfile>> SearchAsync(ConsoleQuery query, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Всего профилей консоли.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken);

    /// <summary>Профилей с привязкой к аккаунту RunX.</summary>
    Task<int> CountLinkedAsync(CancellationToken cancellationToken);

    /// <summary>Профилей, обращавшихся в пределах <see cref="ConsolePresence.OnlineWindow"/> до момента <paramref name="now"/>.</summary>
    Task<int> CountOnlineAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
