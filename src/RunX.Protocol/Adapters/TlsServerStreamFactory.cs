using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace RunX.Protocol.Adapters;

/// <summary>
/// TLS на сервере: оборачивает поток в SslStream и проводит серверную аутентификацию.
/// ALPN предлагает только HTTP/1.1: рукопожатие WebSocket является запросом HTTP/1.1 Upgrade.
/// </summary>
public static class TlsServerStreamFactory
{
    /// <summary>Проводит TLS и возвращает защищённый поток. При ошибке поток освобождается.</summary>
    public static async Task<Stream> AuthenticateAsync(
        Stream inner,
        X509Certificate2 certificate,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inner);

        var options = new SslServerAuthenticationOptions
        {
            ServerCertificate = certificate,
            ClientCertificateRequired = false,
            ApplicationProtocols = [new SslApplicationProtocol("http/1.1")],
        };

        var sslStream = new SslStream(inner, leaveInnerStreamOpen: false);
        try
        {
            await sslStream.AuthenticateAsServerAsync(options, cancellationToken);
            return sslStream;
        }
        catch
        {
            await sslStream.DisposeAsync();
            throw;
        }
    }
}
