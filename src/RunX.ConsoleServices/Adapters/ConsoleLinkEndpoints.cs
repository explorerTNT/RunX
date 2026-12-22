using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.Admin;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршрут привязки для домашней программы RunX Link. Программа обращается по HTTPS на имя RunX,
/// отправляет ник и пароль и получает код привязки, который записывает в файл модуля консоли.
/// Тело читается как JSON с ограничением глубины. Пароль в журнал не пишется.
/// </summary>
internal static class ConsoleLinkEndpoints
{
    /// <summary>Путь маршрута на сервере RunX.</summary>
    public const string LinkPath = AdminRateLimit.ConsoleLinkPath;

    private const string LoginIntent = "login";
    private const string RegisterIntent = "register";

    private static readonly JsonSerializerOptions ReadingOptions = new(JsonSerializerDefaults.Web) { MaxDepth = 4 };

    /// <summary>Добавляет маршрут. Ограничение скорости общее с входом в панель: защита от перебора паролей.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapPost(LinkPath, LinkAsync).RequireRateLimiting(AdminRateLimit.PolicyName);
    }

    private static async Task<IResult> LinkAsync(
        HttpContext context,
        ConsoleLinkService links,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(links);

        ConsoleLinkRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ConsoleLinkRequest>(context.Request.Body, ReadingOptions, cancellationToken);
        }
        catch (JsonException)
        {
            body = null;
        }

        if (string.IsNullOrEmpty(body?.Password) || (body.Intent != LoginIntent && body.Intent != RegisterIntent))
        {
            return ConsoleResponses.Json(
                new ConsoleLinkReply(null, null, ConsoleLinkService.FailedMessage), StatusCodes.Status400BadRequest);
        }

        var result = body.Intent == RegisterIntent
            ? await links.RegisterAsync(body.Nickname, body.Password, body.PasswordRepeat, cancellationToken)
            : await links.SignInAsync(body.Nickname, body.Password, cancellationToken);
        return result.Granted
            ? ConsoleResponses.Json(new ConsoleLinkReply(result.Code, result.Nickname, null))
            : ConsoleResponses.Json(
                new ConsoleLinkReply(null, null, result.Error ?? ConsoleLinkService.FailedMessage), StatusCodes.Status400BadRequest);
    }
}
