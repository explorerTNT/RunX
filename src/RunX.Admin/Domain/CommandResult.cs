namespace RunX.Admin.Domain;

/// <summary>
/// Результат команды: статус и необязательное пояснение на русском для интерфейса.
/// </summary>
public sealed record CommandResult
{
    private CommandResult(CommandStatus status, string? error)
    {
        Status = status;
        Error = error;
    }

    /// <summary>Статус выполнения.</summary>
    public CommandStatus Status { get; }

    /// <summary>Пояснение для интерфейса или null, если команда выполнена.</summary>
    public string? Error { get; }

    /// <summary>Команда выполнена.</summary>
    public bool IsApplied => Status == CommandStatus.Applied;

    /// <summary>Действие выполнено и записано в аудит.</summary>
    public static CommandResult Applied() => new(CommandStatus.Applied, null);

    /// <summary>Объект не найден.</summary>
    public static CommandResult NotFound() => new(CommandStatus.NotFound, "Объект не найден.");

    /// <summary>Действие отклонено: объект уже в нужном состоянии или запрос некорректен.</summary>
    public static CommandResult InvalidState(string error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(CommandStatus.InvalidState, error);
    }
}
