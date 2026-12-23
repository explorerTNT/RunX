namespace RunX.Npln.Domain.Content;

/// <summary>
/// Отказ домена записей игрока: причина и, для отсутствующего ресурса, его тип и имя.
/// Адаптер службы превращает его в ответ NPLN с подробностью NError. Игра читает код подробности,
/// поэтому домен сообщает причину, а не готовый статус транспорта.
/// </summary>
public sealed class NplnContentException : Exception
{
    private NplnContentException(Problem reason, string message, string? kind, string? resource)
        : base(message)
    {
        Reason = reason;
        Kind = kind;
        Resource = resource;
    }

    /// <summary>Причина отказа.</summary>
    public enum Problem
    {
        /// <summary>Запрос составлен неверно.</summary>
        InvalidArgument = 0,

        /// <summary>Ресурса нет: документ, код, сохранение, нарушение.</summary>
        NotFound = 1,

        /// <summary>Игрок не вправе менять чужую запись.</summary>
        PermissionDenied = 2,

        /// <summary>Документ уже есть, хотя его не должно быть.</summary>
        AlreadyExists = 3,

        /// <summary>Условие записи не выполнено: документ изменился с момента чтения.</summary>
        FailedPrecondition = 4,

        /// <summary>Исчерпан предел размера или количества.</summary>
        ResourceExhausted = 5,

        /// <summary>Сервер не выполняет эту операцию.</summary>
        Unimplemented = 6,
    }

    public Problem Reason { get; }

    /// <summary>Тип отсутствующего ресурса, каким он назван в сообщении игре.</summary>
    public string? Kind { get; }

    /// <summary>Имя отсутствующего ресурса, каким оно названо в сообщении игре.</summary>
    public string? Resource { get; }

    /// <summary>Номер операции фиксации (с единицы), в которой произошёл отказ. Ноль для отказа всей фиксации.</summary>
    public int OperationIndex { get; internal set; }

    /// <summary>Вид операции фиксации, в которой произошёл отказ. Для журнала.</summary>
    public string OperationKind { get; internal set; } = string.Empty;

    public static NplnContentException InvalidArgument(string message) => new(Problem.InvalidArgument, message, null, null);

    /// <summary>
    /// Отсутствующий ресурс. В сообщении вид и имя указаны в кавычках: NotFound. reason: "Вид:"имя" Not Found.
    /// Ответ без подробности заставлял игру бесконечно переспрашивать отсутствующий документ.
    /// </summary>
    public static NplnContentException NotFound(string kind, string resource) => new(Problem.NotFound, $"NotFound. reason: \"{kind}:\"{resource}\" Not Found", kind, resource);

    public static NplnContentException PermissionDenied(string message) => new(Problem.PermissionDenied, message, null, null);

    public static NplnContentException AlreadyExists(string message) => new(Problem.AlreadyExists, message, null, null);

    public static NplnContentException FailedPrecondition(string message) => new(Problem.FailedPrecondition, message, null, null);

    public static NplnContentException ResourceExhausted(string message) => new(Problem.ResourceExhausted, message, null, null);

    public static NplnContentException Unimplemented(string message) => new(Problem.Unimplemented, message, null, null);
}
