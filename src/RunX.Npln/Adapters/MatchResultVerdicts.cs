using RunX.Npln.Adapters.Sessions;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters;

/// <summary>
/// Итог матча из службы сессий попадает в таблицы лидеров и счётчики службы расписаний.
/// Регистрируется раньше службы сессий: та добавляет свой приёмник только если его ещё нет.
/// </summary>
public sealed class MatchResultVerdicts(IVerdictRecorder verdicts) : INplnMatchResultSink
{
    public Task AcceptAsync(NplnMatchResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        return verdicts.RecordAsync(VerdictDocumentReader.Read(result.RequestId, result.Fields), cancellationToken);
    }
}
