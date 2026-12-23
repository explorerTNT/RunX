using Nn.Npln.Gamesync.V1;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Сигнал в очередь одного потока KeepUserSession: запрос игры, событие документа,
/// пробуждение комнаты или тик периодического обновления. Читает очередь только сам поток,
/// поэтому ответы никогда не отправляются параллельно.
/// </summary>
public sealed record NplnWatchSignal(NplnWatchSignal.Kinds Kind, string? TargetId = null, KeepUserSessionRequest? Request = null, NplnSessionEvent? Event = null)
{
    public enum Kinds
    {
        Request,
        Completed,
        Document,
        Wake,
        Tick,
    }

    public static readonly NplnWatchSignal Completed = new(Kinds.Completed);

    public static readonly NplnWatchSignal Wake = new(Kinds.Wake);

    public static readonly NplnWatchSignal Tick = new(Kinds.Tick);
}
