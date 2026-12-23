using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Ports.Sessions;

/// <summary>
/// Приём результатов матчей. Его читает служба расписаний и прочие потребители итогов:
/// реализацию регистрирует тот, кому нужны вердикты. Без регистрации результаты считаются
/// пустым приёмником.
/// </summary>
public interface INplnMatchResultSink
{
    /// <summary>Принимает итоговый вердикт матча (status 1). Вызывается после того, как вердикт увидела игра.</summary>
    Task AcceptAsync(NplnMatchResult result, CancellationToken cancellationToken);
}
