using Microsoft.Extensions.Logging;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Доставка событий состояния тем, кто находится за пределами хранилища: наблюдателям
/// KeepUserSession и порту приёма результатов матча. Выполняется вне блокировки хранилища,
/// чтобы медленный читатель не задерживал операции других игроков.
/// </summary>
public sealed class NplnSessionEventDispatcher(NplnWatchHub hub, INplnMatchResultSink results, ILogger<NplnSessionEventDispatcher> logger)
{
    public async Task DispatchAsync(IReadOnlyList<NplnSessionEvent> events)
    {
        foreach (var item in events)
        {
            switch (item.Kind)
            {
                case NplnSessionEvent.Kinds.DocumentChanged:
                    hub.Publish(item);
                    break;
                case NplnSessionEvent.Kinds.RoomChanged:
                case NplnSessionEvent.Kinds.RoomRemoved:
                    hub.Wake(item.RoomId);
                    break;
                case NplnSessionEvent.Kinds.MatchDecided when item.Result is not null:
                    await AcceptAsync(item.Result).ConfigureAwait(false);
                    break;
            }
        }
    }

    private async Task AcceptAsync(NplnMatchResult result)
    {
        try
        {
            await results.AcceptAsync(result, CancellationToken.None).ConfigureAwait(false);
            logger.LogInformation("Итог матча передан в порт приёма результатов: игроков {Players}", result.Fields.GetValueOrDefault("users")?.ArrayValue?.Values.Count ?? 0);
        }
        catch (Exception exception)
        {
            // Порт приёма не должен мешать игре увидеть вердикт.
            logger.LogError(exception, "Порт приёма результатов матча не принял вердикт");
        }
    }
}
