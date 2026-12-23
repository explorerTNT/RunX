using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Выполнение операции над состоянием сессий: одна транзакция хранилища, затем доставка
/// порождённых событий. Отказ домена превращается в статус gRPC до того, как что-то изменилось.
/// </summary>
public sealed class NplnSessionRunner(INplnSessionStore store, NplnSessionEventDispatcher dispatcher)
{
    public async Task<TResult> RunAsync<TResult>(Func<NplnSessionState, TResult> action)
    {
        NplnSessionUpdate<TResult> update;
        try
        {
            update = store.Transact(action);
        }
        catch (NplnSessionRefusal refusal)
        {
            throw NplnRefusals.ToRpc(refusal);
        }

        await dispatcher.DispatchAsync(update.Events).ConfigureAwait(false);
        return update.Value;
    }
}
