namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Отказ внутри правил сессий: домен не знает статусов gRPC, он называет причину и ресурс,
/// а адаптер отвечает статусом с подробностью. Бросается до изменения состояния, чтобы
/// отказанная операция не оставляла частичных изменений.
/// </summary>
public sealed class NplnSessionRefusal(NplnRefusal reason, string message, string? kind = null, string? resource = null)
    : Exception(message)
{
    public NplnRefusal Reason { get; } = reason;

    /// <summary>Вид отсутствующего ресурса для сообщения NotFound.</summary>
    public string? Kind { get; } = kind;

    public string? Resource { get; } = resource;
}
