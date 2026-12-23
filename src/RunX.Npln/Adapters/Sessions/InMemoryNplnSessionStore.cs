using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>Состояние сессий в памяти процесса: один экземпляр на сервер, одна операция за раз. Перезапуск очищает комнаты.</summary>
public sealed class InMemoryNplnSessionStore(TimeProvider clock, NplnSessionTokenIssuer tokens, NplnSessionPolicy policy)
    : INplnSessionStore
{
    private readonly object _gate = new();
    private readonly NplnSessionState _state = new(clock, tokens, policy);

    public NplnSessionUpdate<TResult> Transact<TResult>(Func<NplnSessionState, TResult> action)
    {
        lock (_gate)
        {
            _state.Begin();
            return new NplnSessionUpdate<TResult>(action(_state), _state.Drain());
        }
    }
}
