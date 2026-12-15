using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace RunX.SystemServices.ConnectionTest;

/// <summary>
/// Ответы сервера проверки соединения консоли. Формат запросов и ответов описан в открытой
/// документации по протоколу консоли. Обработчики ничего не хранят и не пишут в журнал.
/// Адрес клиента берётся из соединения: за обратным прокси его подставляет обработка
/// пересланных заголовков хоста.
/// </summary>
public static class ConnectionTestEndpoints
{
    /// <summary>Путь запроса времени сервера и внешнего адреса.</summary>
    public const string TimePath = "/v1/time";

    /// <summary>Путь запроса внешнего адреса.</summary>
    public const string IpPath = "/v1/ip";

    private const string ContentType = "text/plain; charset=utf-8";

    /// <summary>Отвечает временем сервера и внешним адресом клиента.</summary>
    public static async Task WriteTimeAsync(HttpContext context, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(clock);
        var address = ConnectionTestFormat.FormatAddress(context.Connection.RemoteIpAddress);
        var milliseconds = ConnectionTestFormat.ToUnixMilliseconds(clock.GetUtcNow());
        Prepare(context);
        context.Response.Headers[ConnectionTestFormat.UnixTimeHeader] =
            milliseconds.ToString(CultureInfo.InvariantCulture);
        context.Response.Headers[ConnectionTestFormat.GlobalIpHeader] = address;
        await context.Response.WriteAsync(ConnectionTestFormat.TimeBody(milliseconds, address), cancellationToken);
    }

    /// <summary>Отвечает внешним адресом клиента.</summary>
    public static async Task WriteIpAsync(HttpContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var address = ConnectionTestFormat.FormatAddress(context.Connection.RemoteIpAddress);
        Prepare(context);
        context.Response.Headers[ConnectionTestFormat.GlobalIpHeader] = address;
        await context.Response.WriteAsync(ConnectionTestFormat.IpBody(address), cancellationToken);
    }

    private static void Prepare(HttpContext context)
    {
        context.Response.ContentType = ContentType;
        context.Response.Headers.CacheControl = "no-store";
    }
}
