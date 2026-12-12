using System.Globalization;
using System.Net;
using System.Text;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Чтение заголовка PROXY-протокола версии 1 в начале потока: одной строки
/// «PROXY TCP4 адрес-клиента адрес-сервера порт-клиента порт-сервера» с завершением CRLF.
/// </summary>
public static class ProxyProtocolReader
{
    /// <summary>Наибольшая длина заголовка версии 1 вместе с CRLF.</summary>
    public const int MaxHeaderLength = 107;

    private static ReadOnlySpan<byte> Signature => "PROXY "u8;

    /// <summary>
    /// Читает заголовок, если поток начинается с ним. Когда заголовка нет, прочитанные при
    /// проверке байты возвращаются в начало потока, поэтому следующий слой ничего не теряет.
    /// </summary>
    /// <param name="stream">Поток соединения.</param>
    /// <param name="peer">Адрес TCP-пира.</param>
    /// <param name="trustedProxies">Доверенные сети прокси.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// Поток для следующего слоя; адрес клиента из заголовка (null, если заголовка не было
    /// или он не разобрался) и признак отказа: true, если заголовок прислал недоверенный отправитель.
    /// </returns>
    public static async Task<(Stream Stream, EndPoint? ClientEndPoint, bool Rejected)> ReadAsync(
        Stream stream,
        EndPoint? peer,
        IReadOnlyList<TrustedProxyNetwork> trustedProxies,
        CancellationToken cancellationToken)
    {
        var probe = new byte[Signature.Length];
        await stream.ReadExactlyAsync(probe, cancellationToken);
        if (!probe.AsSpan().SequenceEqual(Signature))
        {
            return (new PrefixStream(stream, probe), null, false);
        }

        // Заголовок доверяют только доверенному прокси: иначе клиент подставит чужой адрес.
        if (!IsTrusted(peer, trustedProxies))
        {
            return (stream, null, true);
        }

        var line = await ReadLineAsync(stream, cancellationToken);
        return (stream, line is null ? null : ParseClientEndPoint(line), false);
    }

    /// <summary>
    /// Разбирает строку заголовка без префикса «PROXY »: «TCP4|TCP6 адрес-клиента
    /// адрес-сервера порт-клиента порт-сервера». null, если адрес или порт не разбираются.
    /// </summary>
    public static EndPoint? ParseClientEndPoint(ReadOnlySpan<char> line)
    {
        var fields = line.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length < 5 || (fields[0] != "TCP4" && fields[0] != "TCP6"))
        {
            return null;
        }

        if (!IPAddress.TryParse(fields[1], out var address))
        {
            return null;
        }

        if (!int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            || port > ushort.MaxValue)
        {
            return null;
        }

        return new IPEndPoint(TrustedProxyNetwork.Normalize(address), port);
    }

    // Читает остаток строки до LF. null, если строка не закончилась в пределах допустимой длины.
    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxHeaderLength - Signature.Length];
        var length = 0;

        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length, 1), cancellationToken);
            if (read == 0)
            {
                return null;
            }

            if (buffer[length] == (byte)'\n')
            {
                return Encoding.ASCII.GetString(buffer, 0, length).TrimEnd('\r');
            }

            length++;
        }

        return null;
    }

    private static bool IsTrusted(EndPoint? peer, IReadOnlyList<TrustedProxyNetwork> trustedProxies) =>
        peer is IPEndPoint endPoint && trustedProxies.Any(network => network.Contains(endPoint.Address));
}
