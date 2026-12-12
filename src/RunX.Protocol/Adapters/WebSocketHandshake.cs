using System.Security.Cryptography;
using System.Text;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Рукопожатие WebSocket (RFC 6455): открытие соединения запросом HTTP/1.1.
/// </summary>
/// <remarks>
/// Проверяется только то, без чего обмен невозможен: метод GET, версия 13, заголовки Connection
/// и Upgrade и непустой Sec-WebSocket-Key. Формат ключа не проверяется: клиент NEX предлагает
/// нестандартный ключ и подпротокол, которые строгие проверители RFC 6455 отклоняют.
/// Ответ вычисляется по стандартной формуле из того ключа, который прислал клиент;
/// предложенный подпротокол не подтверждается и не отвергается.
/// </remarks>
public static class WebSocketHandshake
{
    /// <summary>Константа RFC 6455, дописываемая к ключу клиента перед хешированием.</summary>
    public const string MagicGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    /// <summary>Наибольший размер заголовка HTTP-запроса.</summary>
    public const int MaxRequestHeadSize = 16 * 1024;

    /// <summary>
    /// Читает заголовок HTTP-запроса до пустой строки. null, если клиент закрыл соединение
    /// или заголовок не уместился в предел.
    /// </summary>
    public static async Task<string?> TryReadRequestHeadAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxRequestHeadSize];
        var length = 0;

        // Заголовок читается по одному байту: кадры, которые клиент прислал сразу за запросом,
        // должны остаться в потоке для чтения кадров.
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length, 1), cancellationToken);
            if (read == 0)
            {
                return null;
            }

            length += read;
            if (HasTerminator(buffer.AsSpan(0, length)))
            {
                return Encoding.ASCII.GetString(buffer, 0, length);
            }
        }

        return null;
    }

    /// <summary>
    /// Проверяет, что запрос является попыткой перейти на WebSocket: заголовок Upgrade
    /// равен websocket или ключ непустой. Остальные запросы рукопожатием не являются.
    /// </summary>
    public static bool IsUpgradeRequest(string requestHead) =>
        IsGetRequest(requestHead)
        && (EqualsHeader(requestHead, "Upgrade", "websocket") || HasHeader(requestHead, "Sec-WebSocket-Key"));

    /// <summary>
    /// Проверяет запрос рукопожатия и вычисляет Sec-WebSocket-Accept.
    /// </summary>
    public static bool TryGetAcceptKey(string requestHead, out string acceptKey)
    {
        acceptKey = string.Empty;
        if (!IsGetRequest(requestHead)
            || !EqualsHeader(requestHead, "Upgrade", "websocket")
            || !EqualsHeader(requestHead, "Sec-WebSocket-Version", "13")
            || !TryGetHeader(requestHead, "Connection", out var connection)
            || !connection.Contains("upgrade", StringComparison.OrdinalIgnoreCase)
            || !TryGetHeader(requestHead, "Sec-WebSocket-Key", out var key)
            || key.Length == 0)
        {
            return false;
        }

        // Формат ключа намеренно не проверяется: клиент NEX присылает нестандартный ключ.
        acceptKey = ComputeAcceptKey(key);
        return true;
    }

    /// <summary>Вычисляет Sec-WebSocket-Accept: SHA-1 от ключа клиента с константой RFC 6455.</summary>
    public static string ComputeAcceptKey(string key)
    {
        // SHA-1 предписан RFC 6455 и защищает только обмен рукопожатия, а не данные соединения.
#pragma warning disable CA5350 // Слабый алгоритм обязателен для Sec-WebSocket-Accept по RFC 6455.
        var digest = SHA1.HashData(Encoding.ASCII.GetBytes(key + MagicGuid));
#pragma warning restore CA5350
        return Convert.ToBase64String(digest);
    }

    /// <summary>Собирает ответ 101 Switching Protocols.</summary>
    public static byte[] BuildSwitchingProtocolsResponse(string acceptKey) =>
        Encoding.ASCII.GetBytes(
            "HTTP/1.1 101 Switching Protocols\r\n"
            + "Upgrade: websocket\r\n"
            + "Connection: Upgrade\r\n"
            + $"Sec-WebSocket-Accept: {acceptKey}\r\n\r\n");

    /// <summary>Собирает ответ с кодом ошибки без тела.</summary>
    public static byte[] BuildFailureResponse(int statusCode, string reason) =>
        Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {statusCode} {reason}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

    // Заголовок заканчивается пустой строкой: \n\n или \n\r\n.
    private static bool HasTerminator(ReadOnlySpan<byte> head) =>
        head.Length >= 2
        && head[^1] == (byte)'\n'
        && (head[^2] == (byte)'\n' || (head.Length >= 3 && head[^2] == (byte)'\r' && head[^3] == (byte)'\n'));

    private static bool IsGetRequest(string requestHead)
    {
        var endOfLine = requestHead.IndexOf('\n');
        var requestLine = (endOfLine < 0 ? requestHead : requestHead[..endOfLine]).Trim();
        var parts = requestLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 3
            && parts[0].Equals("GET", StringComparison.OrdinalIgnoreCase)
            && parts[2].StartsWith("HTTP/1.", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryGetHeader(string requestHead, string name, out string value)
    {
        value = string.Empty;
        foreach (var line in requestHead.Split('\n').Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon <= 0 || !line[..colon].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            value = line[(colon + 1)..].Trim();
            return true;
        }

        return false;
    }

    private static bool HasHeader(string requestHead, string name) =>
        TryGetHeader(requestHead, name, out var value) && value.Length > 0;

    private static bool EqualsHeader(string requestHead, string name, string expected) =>
        TryGetHeader(requestHead, name, out var value)
        && value.Equals(expected, StringComparison.OrdinalIgnoreCase);
}
