using System.Globalization;
using System.Net;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Доверенная сеть прокси: один адрес или подсеть с префиксом, например «10.0.0.5»
/// или «10.0.0.0/8».
/// </summary>
/// <param name="Address">Адрес сети.</param>
/// <param name="PrefixLength">Число первых битов адреса, которые должны совпасть.</param>
public readonly record struct TrustedProxyNetwork(IPAddress Address, int PrefixLength)
{
    /// <summary>Разбирает адрес или подсеть с префиксом.</summary>
    /// <exception cref="FormatException">Строка не является IP-адресом, или префикс вне диапазона.</exception>
    public static TrustedProxyNetwork Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var parts = value.Split('/', 2);
        if (!IPAddress.TryParse(parts[0].Trim(), out var parsed))
        {
            throw new FormatException($"«{value}» не является IP-адресом.");
        }

        var address = Normalize(parsed);
        var bitCount = address.GetAddressBytes().Length * 8;
        var prefixLength = bitCount;
        if (parts.Length == 2
            && (!int.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out prefixLength)
                || prefixLength > bitCount))
        {
            throw new FormatException($"Префикс в «{value}» должен быть числом от 0 до {bitCount}.");
        }

        return new TrustedProxyNetwork(address, prefixLength);
    }

    /// <summary>Проверяет, входит ли адрес в сеть.</summary>
    public bool Contains(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        var networkBytes = Address.GetAddressBytes();
        var addressBytes = Normalize(address).GetAddressBytes();
        if (networkBytes.Length != addressBytes.Length)
        {
            return false;
        }

        var wholeBytes = PrefixLength / 8;
        for (var index = 0; index < wholeBytes; index++)
        {
            if (networkBytes[index] != addressBytes[index])
            {
                return false;
            }
        }

        var remainingBits = PrefixLength % 8;
        if (remainingBits == 0)
        {
            return true;
        }

        // Маска оставляет старшие биты: в байте они идут первыми.
        var mask = (byte)~(0xFF >> remainingBits);
        return (networkBytes[wholeBytes] & mask) == (addressBytes[wholeBytes] & mask);
    }

    /// <summary>
    /// Приводит IPv4-адрес в IPv6-записи (например, от сокета с двумя стеками) к обычному IPv4.
    /// </summary>
    public static IPAddress Normalize(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }
}
