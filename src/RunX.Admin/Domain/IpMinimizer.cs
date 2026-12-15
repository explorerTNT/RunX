using System.Net;

namespace RunX.Admin.Domain;

/// <summary>
/// Минимизация IP-адреса для журнала аудита: у IPv4 обнуляется последний октет, у IPv6
/// остаётся первые 64 бита. Полный адрес считается потенциально персональными данными
/// и нигде не сохраняется.
/// </summary>
public static class IpMinimizer
{
    /// <summary>Заглушка для отсутствующего адреса.</summary>
    public const string Unknown = "unknown";

    /// <summary>Число байт IPv6-префикса, которое остаётся в записи.</summary>
    public const int IPv6PrefixBytes = 8;

    /// <summary>Возвращает минимизированное представление адреса или <see cref="Unknown"/>.</summary>
    public static string Minimize(IPAddress? address)
    {
        if (address is null)
        {
            return Unknown;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var bytes = address.GetAddressBytes();
        if (bytes.Length == 4)
        {
            return $"{bytes[0]}.{bytes[1]}.{bytes[2]}.0";
        }

        if (bytes.Length != 16)
        {
            return Unknown;
        }

        var prefix = new byte[16];
        Array.Copy(bytes, prefix, IPv6PrefixBytes);
        return new IPAddress(prefix).ToString() + "/64";
    }
}
