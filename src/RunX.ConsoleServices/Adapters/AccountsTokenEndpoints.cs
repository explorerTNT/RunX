using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Обмен кода и токенов сервера аккаунтов (<c>accounts.nintendo.com</c>) на токены.
/// Пароли консоль сюда не присылает, коды и токены из запроса в журнал не пишутся.
/// </summary>
internal static class AccountsTokenEndpoints
{
    /// <summary>Путь обмена кода на токен сессии.</summary>
    public const string SessionTokenPath = "/connect/1.0.0/api/session_token";

    /// <summary>Путь обмена на токены.</summary>
    public const string TokenPath = "/connect/1.0.0/api/token";

    // Код ошибки dauth в читателе не используется: отказы разбора заменяются ошибкой этой службы.
    private static readonly ConsoleRequests Body = new("0000");

    /// <summary>Добавляет маршруты обмена токенами.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapPost(SessionTokenPath, SessionTokenAsync);
        group.MapPost(TokenPath, TokenAsync);
    }

    private static async Task<IResult> SessionTokenAsync(HttpContext context, AccountTokenService tokens, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tokens);

        var form = await ReadFormAsync(context, cancellationToken);
        if (form is null)
        {
            return OAuth(AccountOAuthError.Request());
        }

        // Обмен в форме session_token_code (приложение NSO); консоль им не пользуется, она
        // обменивает код сразу в /api/token. Код авторизации страницы входа и код привязки
        // консоли принимаются под именем session_token_code и под именем code; идентификатор
        // клиента из запроса становится аудиторией токенов кода привязки.
        var code = Optional(form, "session_token_code") ?? Optional(form, "code");
        var sessionToken = code is null ? null : await tokens.ExchangeSessionTokenAsync(code, Optional(form, "client_id"), cancellationToken);
        return sessionToken is null
            ? OAuth(AccountOAuthError.Grant())
            : ConsoleResponses.Json(new Dictionary<string, object> { ["code"] = code!, ["session_token"] = sessionToken });
    }

    private static async Task<IResult> TokenAsync(HttpContext context, AccountTokenService tokens, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tokens);

        var form = await ReadFormAsync(context, cancellationToken);
        var grantType = form is null ? null : Optional(form, "grant_type");
        if (grantType is null)
        {
            return OAuth(AccountOAuthError.Request());
        }

        AccountTokenGrant grant;
        try
        {
            grant = AccountGrantTypes.Parse(grantType);
        }
        catch (FormatException)
        {
            return OAuth(AccountOAuthError.UnsupportedGrant());
        }

        var credential = Credential(form!, grant);
        if (credential is null)
        {
            return OAuth(AccountOAuthError.Request());
        }

        var result = await tokens.ExchangeAsync(
            grant,
            credential,
            Optional(form!, "redirect_uri"),
            Optional(form!, "scope"),
            cancellationToken);
        var set = result.Tokens;
        return set is null
            ? OAuth(AccountOAuthError.Grant())
            : ConsoleResponses.Json(new Dictionary<string, object>
            {
                ["access_token"] = set.AccessToken.Token,
                ["token_type"] = "Bearer",
                ["expires_in"] = set.AccessToken.ExpiresIn,
                ["id_token"] = set.IdToken.Token,
                ["refresh_token"] = set.RefreshToken,
                ["session_token"] = set.SessionToken,
                // Права возвращаются списком строк, как у настоящего сервера аккаунтов.
                ["scope"] = ScopeList(set.Scope),
            });
    }

    private static string[] ScopeList(string scope) => scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string? Credential(IFormCollection form, AccountTokenGrant grant) =>
        grant switch
        {
            AccountTokenGrant.AuthorizationCode => Optional(form, "code"),
            AccountTokenGrant.RefreshToken => Optional(form, "refresh_token"),
            _ => Optional(form, "session_token"),
        };

    // Не форма или слишком длинное поле: запрос не соответствует схеме.
    private static async Task<IFormCollection?> ReadFormAsync(HttpContext context, CancellationToken cancellationToken)
    {
        try
        {
            return await Body.ReadFormAsync(context, cancellationToken);
        }
        catch (ConsoleRequestException)
        {
            return null;
        }
    }

    private static string? Optional(IFormCollection form, string name)
    {
        try
        {
            return Body.OptionalString(form, name, ConsoleRequests.MaxTokenLength);
        }
        catch (ConsoleRequestException)
        {
            return null;
        }
    }

    private static IResult OAuth(AccountOAuthError error) => ConsoleResponses.Json(error, StatusCodes.Status400BadRequest);
}
