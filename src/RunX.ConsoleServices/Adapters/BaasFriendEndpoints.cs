using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты друзей сервера аккаунтов консоли: списки друзей, заявок и связей. RunX
/// отвечает пустыми списками в конверте настоящего сервера, чтобы модуль друзей консоли
/// завершил синхронизацию. Заявки не принимаются: код друга неизвестен.
/// </summary>
internal static class BaasFriendEndpoints
{
    private static readonly string[] Versions = ["/2.0.0", "/1.0.0"];

    /// <summary>Имя сервера приглашений друзей: на нём живёт отдельный путь входящих приглашений.</summary>
    public const string InvitationsHost = "app.lp1.five.nintendo.net";

    /// <summary>Добавляет маршруты друзей.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        // Приглашений нет: пустой список в конверте настоящего сервера приглашений.
        group.MapGet("/v2/users/{id}/invitations/inbox", InvitationsAsync).RequireHost(InvitationsHost);
        foreach (var version in Versions)
        {
            group.MapGet($"{version}/users/{{id}}/friends", ListAsync);
            group.MapGet($"{version}/users/{{id}}/friend_requests", ListAsync);
            group.MapGet($"{version}/users/{{id}}/friend_requests/inbox", ListAsync);
            group.MapGet($"{version}/users/{{id}}/friend_requests/outbox", ListAsync);
            group.MapGet($"{version}/users/{{id}}/relationships", ListAsync);
            group.MapGet($"{version}/users/{{id}}/blocks", ListAsync);
        }

        group.MapGet("/2.0.0/users/{id}/relationships/{target}", RelationshipAsync);
        group.MapPost("/2.0.0/friend_requests", RejectRequestAsync);
        group.MapPatch("/2.0.0/friend_requests/{id}", RejectRequestAsync);
        group.MapDelete("/2.0.0/friend_requests/{id}", RejectRequestAsync);
    }

    private static IResult ListAsync() => ConsoleResponses.Json(BaasFriendLists.Empty());

    private static IResult InvitationsAsync() => ConsoleResponses.Json(BaasFriendLists.NoInvitations());

    // Связь с другим пользователем: не друзья, заявки не отправлялись.
    private static async Task<IResult> RelationshipAsync(string id, string target, HttpContext context, BaasAccountService users, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var document = await users.DocumentAsync(target, cancellationToken);
        return ConsoleResponses.Json(BaasFriendLists.Relationship(id, target, document));
    }

    // Код друга неизвестен: заявка отклоняется как отсутствующий ресурс.
    private static IResult RejectRequestAsync(HttpContext context) => throw BaasGuard.NotFound(context);
}
