using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Сервер изображений BaaS: стандартный аватар. Маршрут привязан к имени сервера
/// изображений, потому что путь <c>/1/{image}</c> общий и не должен отвечать на других
/// серверах. Любое имя изображения отдаёт один образ.
/// </summary>
internal static class AvatarEndpoints
{
    private const string CacheControl = "public, max-age=86400";

    /// <summary>Добавляет маршруты сервера изображений.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapGet(ConsoleAvatar.SmallRequestPath + "{image}", SmallAsync).RequireHost(ConsoleAvatar.CdnHost);
        group.MapGet(ConsoleAvatar.LargeRequestPath + "{image}", LargeAsync).RequireHost(ConsoleAvatar.CdnHost);
    }

    private static IResult SmallAsync(HttpContext context, ConsoleAvatarImage avatars) => Image(context, avatars.Small);

    private static IResult LargeAsync(HttpContext context, ConsoleAvatarImage avatars) => Image(context, avatars.Large);

    private static IResult Image(HttpContext context, ReadOnlyMemory<byte> image)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.Headers.CacheControl = CacheControl;
        return Results.Bytes(image, ConsoleAvatarImage.ContentType);
    }
}
