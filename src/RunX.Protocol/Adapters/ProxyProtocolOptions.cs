namespace RunX.Protocol.Adapters;

/// <summary>
/// Настройки PROXY-протокола версии 1: строки с адресом клиента, которую обратный прокси
/// дописывает перед TLS, если он передаёт соединение, не завершая TLS сам.
/// </summary>
public sealed class ProxyProtocolOptions
{
    /// <summary>Включён ли разбор заголовка. По умолчанию выключен: поток сразу уходит в TLS.</summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// Доверенные адреса прокси: адрес или подсеть с префиксом. Заголовок принимается
    /// только от них, иначе любой клиент мог бы подставить чужой адрес.
    /// </summary>
    public IReadOnlyList<string> TrustedProxies { get; init; } = [];
}
