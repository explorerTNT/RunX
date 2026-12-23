using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Ports.Sessions;

/// <summary>Состояние комнат, подбора и документов на время проверки консоли.</summary>
public interface INplnSessionStore
{
    /// <summary>
    /// Выполняет действие с исключительным доступом к состоянию и возвращает результат вместе
    /// с событиями, которые действие породило. Действие не должно вызывать исключений после
    /// первого изменения состояния: отказ проверяется до изменения.
    /// </summary>
    NplnSessionUpdate<TResult> Transact<TResult>(Func<NplnSessionState, TResult> action);
}
