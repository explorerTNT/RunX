using RunX.Npln.Domain.Content;

namespace RunX.Npln.Ports.Content;

/// <summary>
/// Хранилище пользовательского контента: всё, что службы записей держат поверх документов игрока.
/// Короткие имена документов, индекс площади, коды сценариев и повторов, теги отрядов и жалобы.
/// Пока всё лежит в памяти процесса; позже порт закроет PostgreSQL.
/// </summary>
public interface INplnUgcStore
{
    /// <summary>Короткое имя документа по коду.</summary>
    Task<NplnShortAlias?> FindShortAliasAsync(string code, CancellationToken cancellationToken);

    Task SaveShortAliasAsync(NplnShortAlias alias, CancellationToken cancellationToken);

    /// <summary>Все записи индекса площади.</summary>
    Task<IReadOnlyList<NplnPlazaEntry>> ListPlazaAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Изменение записи индекса площади одним шагом. Функция получает текущую запись (null, если её нет)
    /// и возвращает новую запись либо null, если менять ничего не нужно.
    /// </summary>
    Task<NplnPlazaEntry?> UpdatePlazaAsync(string path, Func<NplnPlazaEntry?, NplnPlazaEntry?> change, CancellationToken cancellationToken);

    /// <summary>Путь документа сценария по коду.</summary>
    Task<string?> FindScenarioAsync(string code, CancellationToken cancellationToken);

    Task SaveScenarioAsync(string code, string path, CancellationToken cancellationToken);

    Task<NplnReplayCode?> FindReplayAsync(string code, CancellationToken cancellationToken);

    /// <summary>Возвращает код повтора, который уже есть, или запоминает присланное.</summary>
    Task<NplnReplayCode> ReplayOrAddAsync(NplnReplayCode candidate, CancellationToken cancellationToken);

    Task<NplnLeagueTag?> FindTagAsync(string id, CancellationToken cancellationToken);

    /// <summary>Возвращает тег, который уже есть, или запоминает присланный.</summary>
    Task<NplnLeagueTag> TagOrAddAsync(NplnLeagueTag candidate, CancellationToken cancellationToken);

    Task AddReportAsync(NplnScreeningReport report, CancellationToken cancellationToken);

    /// <summary>Жалобы, которые сервер держит.</summary>
    Task<IReadOnlyList<NplnScreeningReport>> ListReportsAsync(CancellationToken cancellationToken);
}
