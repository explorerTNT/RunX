using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты страниц RunX на месте веб-приложений Nintendo: магазин и приложение
/// Nintendo Switch Online. Любой путь на их именах серверов отдаёт страницу
/// (<see cref="PlaceholderPage"/>) с запретом кеширования.
/// </summary>
internal static class PlaceholderPageEndpoints
{
    private static readonly string[] Methods = ["GET", "HEAD"];

    /// <summary>Добавляет маршруты страниц.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapMethods("/{**path}", Methods, PageAsync).RequireHost(PlaceholderPage.Hosts);
    }

    private static IResult PageAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Text(PlaceholderPage.Render(context.Request.Headers.Host.ToString()), PlaceholderPage.ContentType);
    }
}
