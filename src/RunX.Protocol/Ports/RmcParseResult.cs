using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Результат разбора сообщения RMC.
/// </summary>
public sealed class RmcParseResult
{
    /// <summary>
    /// Создаёт результат разбора.
    /// </summary>
    public RmcParseResult(RmcMessage? message, Exception? error)
    {
        Message = message;
        Error = error;
    }

    /// <summary>
    /// Разобранное сообщение. null, если не совпала длина. При обрыве тела сообщение
    /// заполнено частично, поэтому сначала проверяйте <see cref="Error"/>.
    /// </summary>
    public RmcMessage? Message { get; }

    /// <summary>Ошибка разбора или null, если её не было.</summary>
    public Exception? Error { get; }
}
