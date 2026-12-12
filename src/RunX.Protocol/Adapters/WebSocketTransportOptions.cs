using System.Net;
using System.Security.Cryptography.X509Certificates;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Настройки транспорта WebSocket поверх TLS. Рукопожатие всегда идёт по защищённому
/// соединению, поэтому сертификат сервера обязателен.
/// </summary>
public sealed class WebSocketTransportOptions
{
    /// <summary>Адрес, на котором сервер принимает TCP-соединения. Порт 0 выбирает свободный порт.</summary>
    public required IPEndPoint EndPoint { get; init; }

    /// <summary>
    /// Сертификат сервера для TLS. Остаётся во владении вызывающего кода: транспорт его не освобождает.
    /// </summary>
    public required X509Certificate2 Certificate { get; init; }

    /// <summary>PROXY-протокол. По умолчанию выключен.</summary>
    public ProxyProtocolOptions ProxyProtocol { get; init; } = new();

    /// <summary>Предельное время на PROXY-заголовок, TLS и HTTP-рукопожатие. Больше нуля.</summary>
    public TimeSpan HandshakeTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Предельное время записи одного сообщения в сокет. Больше нуля.</summary>
    public TimeSpan SendTimeout { get; init; } = TimeSpan.FromSeconds(10);
}
