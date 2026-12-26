namespace RunX.Admin.Ports;

/// <summary>
/// Порт источника профилей консоли: перечисляет профили страницами в порядке источника.
/// Реализуют службы консоли над своим хранилищем пользователей; поиск, страницы и счётчики
/// делает панель в <see cref="IConsoleProfiles"/>.
/// </summary>
public interface IConsoleProfileSource
{
    /// <summary>Возвращает страницу записей: пропускает <paramref name="offset"/> записей и отдаёт до <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<ConsoleProfileEntry>> ListAsync(int offset, int limit, CancellationToken cancellationToken);
}
