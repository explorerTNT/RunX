using System.Globalization;
using System.Net;

namespace RunX.SystemServices.ConnectionTest;

/// <summary>
/// Формат ответов сервера проверки соединения консоли. Время сервера и внешний адрес клиента
/// выдаются двумя строками в теле и повторяются в заголовках: консоль читает оба варианта.
/// </summary>
public static class ConnectionTestFormat
{
    /// <summary>Заголовок со временем сервера в миллисекундах Unix.</summary>
    public const string UnixTimeHeader = "X-NINTENDO-UNIXTIME";

    /// <summary>Заголовок с внешним адресом клиента.</summary>
    public const string GlobalIpHeader = "X-NINTENDO-GLOBAL-IP";

    /// <summary>Переводит время в миллисекунды Unix без влияния настроек языка сервера.</summary>
    public static long ToUnixMilliseconds(DateTimeOffset now) => now.ToUnixTimeMilliseconds();

    /// <summary>
    /// Адрес клиента в текстовом виде. Адрес IPv4, пришедший в записи IPv6, возвращается как IPv4.
    /// Для отсутствующего адреса возвращается пустая строка.
    /// </summary>
    public static string FormatAddress(IPAddress? address)
    {
        if (address is null)
        {
            return string.Empty;
        }
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }

    /// <summary>Тело ответа времени: миллисекунды Unix, затем адрес клиента, каждый на своей строке.</summary>
    public static string TimeBody(long unixMilliseconds, string address) =>
        unixMilliseconds.ToString(CultureInfo.InvariantCulture) + "\n" + address + "\n";

    /// <summary>Тело ответа внешнего адреса: адрес клиента на одной строке.</summary>
    public static string IpBody(string address) => address + "\n";
}
