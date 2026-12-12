using System.Net;

namespace RunX.Protocol.Domain;

/// <summary>
/// Выбор локальной и публичной станции из адресов, которые прислал клиент, и проверка,
/// является ли адрес локальным (частным).
/// </summary>
/// <remarks>
/// Станции выбираются по адресу, а не по флагу Public: клиент часто присылает и локальный,
/// и публичный адреса без флага <see cref="StationUrlFlags.Public"/>, и выбор по флагу
/// их перепутал бы. От выбора зависит, какие адреса получат другие игроки.
/// </remarks>
public static class StationSelector
{
    /// <summary>
    /// Признак локального адреса: частные диапазоны, петля, локальная связь и блок 100.64.0.0/10
    /// (CGNAT). Адрес за CGNAT извне так же недостижим, как частный. Неразбираемый адрес
    /// локальным не считается.
    /// </summary>
    public static bool IsLocal(string address)
    {
        ArgumentNullException.ThrowIfNull(address);

        // Адрес разбирается целиком и проверяется по диапазонам: сравнение префикса строки
        // относило бы к частным публичные адреса с таким же началом.
        if (!IPAddress.TryParse(address, out var ip))
        {
            return false;
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        return IsPrivateNetwork(ip)
            || IPAddress.IsLoopback(ip)
            || IsLinkLocal(ip)
            || IsCarrierGradeNat(ip);
    }

    /// <summary>
    /// Выбирает из списка локальную станцию (первую с локальным адресом) и публичную
    /// (первую с остальным адресом). Станции без параметра address пропускаются.
    /// Если локального адреса нет, локальной становится первая станция без флага
    /// <see cref="StationUrlFlags.Public"/>, а если и такой нет, первый адрес списка.
    /// Публичной станции может не быть.
    /// </summary>
    public static (StationUrl? Local, StationUrl? Public) Select(IReadOnlyList<StationUrl> urls)
    {
        ArgumentNullException.ThrowIfNull(urls);

        StationUrl? local = null;
        StationUrl? publicStation = null;

        foreach (var url in urls)
        {
            var address = url.Get("address");
            if (address.Length == 0)
            {
                continue;
            }

            if (IsLocal(address))
            {
                local ??= url;
            }
            else
            {
                publicStation ??= url;
            }
        }

        local ??= urls.FirstOrDefault(url => (url.GetInt("type") & (int)StationUrlFlags.Public) == 0)
            ?? urls.FirstOrDefault();

        return (local, publicStation);
    }

    // Частные диапазоны: для IPv4 это 10.0.0.0/8, 172.16.0.0/12 и 192.168.0.0/16, для IPv6 fc00::/7.
    private static bool IsPrivateNetwork(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        if (bytes.Length == 4)
        {
            return bytes[0] == 10
                || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
                || (bytes[0] == 192 && bytes[1] == 168);
        }

        return (bytes[0] & 0xFE) == 0xFC;
    }

    // Локальная связь: для IPv4 это 169.254.0.0/16, для IPv6 fe80::/10.
    private static bool IsLinkLocal(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        if (bytes.Length == 4)
        {
            return bytes[0] == 169 && bytes[1] == 254;
        }

        return bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80;
    }

    private static bool IsCarrierGradeNat(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 && bytes[0] == 100 && bytes[1] is >= 64 and <= 127;
    }
}
