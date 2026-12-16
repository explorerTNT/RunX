using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты сервера аккаунтов консоли (BaaS) с пользователем: чтение и изменение
/// пользователя, аккаунты устройства, привязка, каналы уведомлений и загрузка изображения.
/// Токен доступа не проверяется: на этом этапе RunX не хранит выданные токены BaaS.
/// Ответ на изменение и на канал уведомлений обязан быть полным объектом: пустой ответ
/// обрывает привязку консоли.
/// </summary>
internal static class BaasUserEndpoints
{
    /// <summary>Наибольшая длина изображения профиля в base64: вместимо в предел тела маршрута.</summary>
    public const int MaxImageLength = 384 * 1024;

    /// <summary>Наибольший размер тела загрузки изображения: base64 занимает больше самого изображения.</summary>
    public const long UploadBodyLimit = 512 * 1024;

    // Код ошибки dauth в читателе не используется: отказы разбора заменяются ошибкой этой службы.
    private static readonly ConsoleRequests Body = new("0000");

    private static readonly string[] PatchContentTypes =
    [
        "application/json",
        "application/json-patch+json",
        "application/merge-patch+json",
    ];

    /// <summary>
    /// Добавляет маршруты BaaS с пользователем. <paramref name="uploads"/> принимает
    /// маршруты с большим телом: изображение профиля приходит в base64.
    /// </summary>
    public static void Map(RouteGroupBuilder group, RouteGroupBuilder uploads)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(uploads);

        group.MapGet(BaasEndpoints.UserPath, GetUserAsync);
        group.MapPatch(BaasEndpoints.UserPath, PatchUserAsync);
        group.MapPost("/1.0.0/users/{id}/link", LinkAsync);
        group.MapPost("/1.0.0/users/{id}/unlink", GetUserAsync);
        group.MapPost("/1.0.0/users/{id}/generate_code", GetUserAsync);
        group.MapPatch(BaasEndpoints.DeviceAccountPath, GetUserAsync);
        group.MapGet("/1.0.0/users/{id}/device_histories", GetUserAsync);
        group.MapDelete(BaasEndpoints.DeviceAccountPath, DeleteDeviceAccountAsync);
        group.MapPost("/1.0.0/devices/me/delete", DeleteCurrentDeviceAsync);
        group.MapGet(BaasEndpoints.PushChannelPath, GetPushChannelAsync);
        group.MapPut(BaasEndpoints.PushChannelPath, PutPushChannelAsync);
        group.MapPost(BaasEndpoints.PushChannelPath, PutPushChannelAsync);
        group.MapDelete(BaasEndpoints.PushChannelPath, DeletePushChannelAsync);
        uploads.MapPost("/1.0.0/image_upload", UploadImageAsync);
    }

    // Отвязка, смена кода друга и обновление присутствия возвращают объект пользователя без
    // изменений: друзья RunX появятся на этапе игровых сессий, а присутствие консоль шлёт иначе.
    private static async Task<IResult> GetUserAsync(string id, HttpContext context, BaasAccountService users, CancellationToken cancellationToken) =>
        await users.DocumentAsync(id, cancellationToken) is { } document
            ? ConsoleResponses.Json(document)
            : throw BaasGuard.NotFound(context);

    private static Task<IResult> PatchUserAsync(string id, HttpContext context, BaasAccountService users, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            RequirePatchContentType(context);
            using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
            var user = await users.PatchUserAsync(id, Body.ParseJson(await reader.ReadToEndAsync(cancellationToken)), cancellationToken);
            return user is null ? throw BaasGuard.NotFound(context) : ConsoleResponses.Json(await users.DocumentAsync(user, cancellationToken));
        });

    private static Task<IResult> LinkAsync(string id, HttpContext context, BaasAccountService users, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            var form = await Body.ReadFormAsync(context, cancellationToken);
            _ = Body.RequireString(form, "idp");
            var user = await users.LinkAsync(id, Body.RequireString(form, "idToken", ConsoleRequests.MaxTokenLength), cancellationToken);
            return user is null ? throw BaasGuard.NotFound(context) : ConsoleResponses.Json(await users.DocumentAsync(user, cancellationToken));
        });

    private static async Task<IResult> DeleteDeviceAccountAsync(string id, string device, HttpContext context, BaasAccountService users, CancellationToken cancellationToken) =>
        await users.RemoveDeviceAccountAsync(id, device, cancellationToken) is null
            ? throw BaasGuard.NotFound(context)
            : Results.NoContent();

    // Удаление текущего аккаунта устройства: идентификатор берётся из токена доступа без проверки подписи.
    private static async Task<IResult> DeleteCurrentDeviceAsync(HttpContext context, BaasAccountService users, CancellationToken cancellationToken)
    {
        if (ConsoleBearer.Read(context.Request) is { } token && TryReadDevice(token) is { } device)
        {
            await users.RemoveDeviceAccountAsync(device.User, device.Device, cancellationToken);
        }

        return Results.NoContent();
    }

    private static Task<IResult> GetPushChannelAsync(string user, string device, HttpContext context, BaasAccountService users, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
            await users.FindPushChannelAsync(user, device, cancellationToken) is { } channel
                ? ConsoleResponses.Json(channel.ToDocument())
                : throw BaasGuard.NotFound(context));

    private static Task<IResult> PutPushChannelAsync(string user, string device, HttpContext context, BaasAccountService users, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            var json = Body.RequireObject(await Body.ReadJsonAsync(context, cancellationToken));
            var channel = await users.SavePushChannelAsync(
                user,
                device,
                Body.RequireString(json, "service"),
                Body.RequireString(json, "deviceToken", ConsoleRequests.MaxTokenLength),
                cancellationToken);
            return ConsoleResponses.Json(channel.ToDocument());
        });

    private static async Task<IResult> DeletePushChannelAsync(string user, string device, BaasAccountService users, CancellationToken cancellationToken)
    {
        await users.RemovePushChannelAsync(user, device, cancellationToken);
        return Results.NoContent();
    }

    // Содержимое изображения проверяется и отбрасывается: RunX не хранит изображения пользователей.
    private static Task<IResult> UploadImageAsync(HttpContext context, TimeProvider clock, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            var json = Body.RequireObject(await Body.ReadJsonAsync(context, cancellationToken));
            BaasImageUpload.Validate(Body.RequireString(json, "rawContent", MaxImageLength));
            var response = BaasImageUpload.Response(Body.RequireString(json, "ownerId"), clock.GetUtcNow().ToUnixTimeSeconds());
            return ConsoleResponses.Json(response, StatusCodes.Status201Created);
        });

    private static (string User, string Device)? TryReadDevice(string token)
    {
        try
        {
            var payload = JsonWebToken.Parse(token).Payload;
            var user = payload.GetProperty("sub").GetString();
            var device = payload.GetProperty("bs:did").GetString();
            return ConsoleAccountIds.IsConsoleId(user) && ConsoleAccountIds.IsConsoleId(device) ? (user!, device!) : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static void RequirePatchContentType(HttpContext context)
    {
        var contentType = context.Request.ContentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (contentType is null || !PatchContentTypes.Contains(contentType))
        {
            throw BaasGuard.Invalid(context);
        }
    }
}
