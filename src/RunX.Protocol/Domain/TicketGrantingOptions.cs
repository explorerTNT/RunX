using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Настройки точки выдачи билетов. Экземпляр неизменяемый, значения задаются при создании,
/// значений по умолчанию нет.
/// </summary>
public sealed class TicketGrantingOptions
{
    /// <summary>Учётная запись защищённой точки, для которой выдаются билеты. Обязательна.</summary>
    public required SecureAccount Secure { get; init; }

    /// <summary>Адрес защищённой точки, который сообщается клиенту в данных подключения.</summary>
    public required StationUrl SecureStationUrl { get; init; }

    /// <summary>Специальные протоколы из данных подключения.</summary>
    public IReadOnlyList<byte> SpecialProtocols { get; init; } = [];

    /// <summary>Имя сервера в ответе (строка возврата).</summary>
    public string ServerName { get; init; } = string.Empty;

    /// <summary>Разрешение пользователя: без него билет не выдаётся. Обязательно.</summary>
    public required ILoginAuthorizer Authorizer { get; init; }

    // Проверяет, что обязательные значения заданы.
    internal void EnsureValid()
    {
        ArgumentNullException.ThrowIfNull(Secure);
        ArgumentNullException.ThrowIfNull(SecureStationUrl);
        ArgumentNullException.ThrowIfNull(SpecialProtocols);
        ArgumentNullException.ThrowIfNull(ServerName);
        ArgumentNullException.ThrowIfNull(Authorizer);
    }
}
