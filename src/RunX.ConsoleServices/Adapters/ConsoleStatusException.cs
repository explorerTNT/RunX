using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Отказ службы с готовым телом и кодом состояния HTTP: ошибки BaaS и Accounts отличаются
/// от ошибок dauth и aauth форматом и кодами. Тело не содержит значений из запроса,
/// поэтому исключение безопасно для журнала.
/// </summary>
public sealed class ConsoleStatusException : Exception
{
    /// <summary>Создаёт отказ с кодом состояния и телом ответа.</summary>
    /// <param name="statusCode">Код состояния HTTP.</param>
    /// <param name="body">Тело ответа в JSON.</param>
    public ConsoleStatusException(int statusCode, object body) : base($"Служба консоли ответила кодом {statusCode}.")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(statusCode, 400);
        ArgumentNullException.ThrowIfNull(body);
        StatusCode = statusCode;
        Body = body;
    }

    /// <summary>Код состояния HTTP ответа.</summary>
    public int StatusCode { get; }

    /// <summary>Тело ответа в JSON.</summary>
    public object Body { get; }
}
