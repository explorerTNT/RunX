using RunX.Npln.Domain;

namespace RunX.Npln.Ports;

/// <summary>
/// Приём итогов матча от службы сессий (итоговый вердикт судьи, status 1). Итоги попадают в таблицы лидеров
/// и общие счётчики, которые игра читает через LeaderboardService и GlobalCounterService.
/// </summary>
public interface IVerdictRecorder
{
    /// <summary>
    /// Принимает итог; повтор того же итога и null ничего не меняют. Поля вердикта судьи разбираются в итог
    /// адаптером VerdictDocumentReader.Read(идентификатор запроса, поля вердикта).
    /// </summary>
    Task RecordAsync(RecordedVerdict? verdict, CancellationToken cancellationToken);
}
