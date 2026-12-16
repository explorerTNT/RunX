using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using RunX.Admin;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты сервера аккаунтов (Accounts) на имени <c>accounts.nintendo.com</c>: страница
/// входа RunX, обмен кода и токенов на токены и набор ключей издателя. Путь
/// <c>/1.0.0/certificates</c> привязан к имени сервера: у BaaS тот же путь с другим
/// идентификатором ключа. Пароли и токены из запроса в журнал не пишутся.
/// </summary>
internal static class AccountsEndpoints
{
    /// <summary>Имя сервера аккаунтов.</summary>
    public const string Host = "accounts.nintendo.com";

    /// <summary>Путь страницы входа.</summary>
    public const string AuthorizePath = "/connect/1.0.0/authorize";

    /// <summary>Путь обмена кода на токен сессии.</summary>
    public const string SessionTokenPath = "/connect/1.0.0/api/session_token";

    /// <summary>Путь обмена на токены.</summary>
    public const string TokenPath = "/connect/1.0.0/api/token";

    /// <summary>Путь набора ключей издателя Accounts.</summary>
    public const string CertificatesPath = "/1.0.0/certificates";

    /// <summary>
    /// Путь страницы входа для браузера консоли. Браузер пускает только адреса из своего списка,
    /// среди них адрес поиска Google по обычному HTTP. Модуль заменяет адрес страницы на
    /// <c>http://…/search?…</c> с параметрами запроса авторизации, поэтому страница входа и отправка
    /// формы доступны и по этому пути.
    /// </summary>
    public const string SearchAliasPath = "/search";

    /// <summary>Адрес отправки формы на пути для браузера консоли: знак вопроса обязателен для списка браузера.</summary>
    public const string SearchAliasFormAction = "/search?runx";

    private const string InvalidRequestMessage =
        "Запрос авторизации неполный: вернитесь на консоль и начните привязку аккаунта заново.";

    private const string UnknownIntentMessage = "Неизвестное действие. Отправьте форму входа или форму регистрации.";

    // Код ошибки dauth в читателе не используется: отказы разбора заменяются ошибкой этой службы.
    private static readonly ConsoleRequests Body = new("0000");

    /// <summary>
    /// Добавляет маршруты Accounts. <paramref name="forms"/> принимает отправку формы:
    /// она защищена от подделки межсайтовых запросов и ограничена политикой скорости панели.
    /// </summary>
    public static void Map(RouteGroupBuilder group, RouteGroupBuilder forms)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(forms);

        group.MapGet(AuthorizePath, AuthorizePageAsync);
        group.MapGet(SearchAliasPath, AuthorizePageAsync);
        group.MapPost(SessionTokenPath, SessionTokenAsync);
        group.MapPost(TokenPath, TokenAsync);
        group.MapGet(CertificatesPath, CertificatesAsync).RequireHost(Host);
        forms.MapPost(AuthorizePath, AuthorizeSubmitAsync)
            .AddEndpointFilter<ConsoleAntiforgeryFilter>()
            .RequireRateLimiting(AdminRateLimit.PolicyName);
        forms.MapPost(SearchAliasPath, AuthorizeSubmitAsync)
            .AddEndpointFilter<ConsoleAntiforgeryFilter>()
            .RequireRateLimiting(AdminRateLimit.PolicyName);
    }

    private static IResult CertificatesAsync(ConsoleIssuerKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return ConsoleResponses.Json(keys.AccountsKeys);
    }

    private static IResult AuthorizePageAsync(HttpContext context, IAntiforgery antiforgery)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(antiforgery);

        // Заголовки запрета кеширования ставит служба защиты от подделки запроса вместе с cookie.
        var parameters = ReadParameters(context.Request.Query);
        if (parameters is null)
        {
            return PageError();
        }

        var tokens = antiforgery.GetAndStoreTokens(context);
        var model = AuthorizePageModel.ForRequest(tokens.FormFieldName, tokens.RequestToken!, parameters);
        return Page(AuthorizePage.Render(WithFormAction(context, model)));
    }

    // Формы отправляются на тот же путь, по которому открыта страница, когда это путь для браузера
    // консоли: адрес отправки тоже должен проходить список браузера.
    private static AuthorizePageModel WithFormAction(HttpContext context, AuthorizePageModel model) =>
        context.Request.Path.StartsWithSegments(SearchAliasPath) ? model.WithFormAction(SearchAliasFormAction) : model;

    private static async Task<IResult> AuthorizeSubmitAsync(
        HttpContext context,
        AccountAuthorizationService authorizations,
        IAntiforgery antiforgery,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizations);
        ArgumentNullException.ThrowIfNull(antiforgery);

        IFormCollection form;
        try
        {
            form = await Body.ReadFormAsync(context, cancellationToken);
        }
        catch (ConsoleRequestException)
        {
            return PageError();
        }

        var parameters = ReadParameters(form);
        if (parameters is null)
        {
            return PageError();
        }

        var tokens = antiforgery.GetAndStoreTokens(context);
        var model = WithFormAction(context, AuthorizePageModel.ForRequest(tokens.FormFieldName, tokens.RequestToken!, parameters));

        var intent = Optional(form, AuthorizePage.IntentField) ?? string.Empty;
        var nickname = Optional(form, "nickname");
        if (intent is not (AuthorizePageModel.SignInIntent or AuthorizePageModel.RegisterIntent))
        {
            return Page(AuthorizePage.Render(model.WithError(string.Empty, UnknownIntentMessage, nickname)));
        }

        // Неверный пароль возвращает ту же страницу с сообщением и код 200.
        var request = AccountAuthorizationRequest.Parse(parameters.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));
        var password = Optional(form, "password");
        var result = intent == AuthorizePageModel.SignInIntent
            ? await authorizations.SignInAsync(request, nickname, password, cancellationToken)
            : await authorizations.RegisterAsync(request, nickname, password, Optional(form, "passwordRepeat"), cancellationToken);
        return result.Granted
            ? Redirect(context, result.Code!, result.CodeValue!)
            : Page(AuthorizePage.Render(model.WithError(intent, result.Error, nickname)));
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

        // Код консоль присылает под именем session_token_code; принимается и имя code.
        var code = Optional(form, "session_token_code") ?? Optional(form, "code");
        var sessionToken = code is null ? null : await tokens.ExchangeSessionTokenAsync(code, cancellationToken);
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
                ["scope"] = set.Scope,
            });
    }

    private static string? Credential(IFormCollection form, AccountTokenGrant grant) =>
        grant switch
        {
            AccountTokenGrant.AuthorizationCode => Optional(form, "code"),
            AccountTokenGrant.RefreshToken => Optional(form, "refresh_token"),
            _ => Optional(form, "session_token"),
        };

    // Код уходит в адрес возврата дважды: в строке запроса и во фрагменте. Какой из них
    // разбирает апплет консоли, по открытым данным не выяснено. Заголовок задаётся строкой
    // без разбора адреса: класс Uri нормализует неизвестную схему и добавляет косую черту.
    private static IResult Redirect(HttpContext context, AuthorizationCode code, string codeValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        var query = "code=" + Uri.EscapeDataString(codeValue)
            + (code.State.Length > 0 ? "&state=" + Uri.EscapeDataString(code.State) : string.Empty)
            + "&session_state=" + Uri.EscapeDataString(code.SessionState);
        var separator = code.RedirectUri.Contains('?') ? "&" : "?";
        // Заголовок задаётся строкой без разбора адреса: типизированное свойство и класс Uri
        // нормализуют неизвестную схему и добавляют косую черту к адресу консоли.
        context.Response.Headers[HeaderNames.Location] = code.RedirectUri + separator + query + "#" + query;
        return Results.StatusCode(StatusCodes.Status302Found);
    }

    private static IResult OAuth(AccountOAuthError error) => ConsoleResponses.Json(error, StatusCodes.Status400BadRequest);

    private static IResult Page(string html) => Results.Text(html, AuthorizePage.ContentType);

    private static IResult PageError() => Results.Text(
        AuthorizePage.RenderError(InvalidRequestMessage), AuthorizePage.ContentType, statusCode: StatusCodes.Status400BadRequest);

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

    // Параметры запроса авторизации: из строки запроса или из скрытых полей формы.
    // Поля самой формы (вид отправки, ник, пароль, маркер защиты) параметрами не являются.
    private static IReadOnlyDictionary<string, string>? ReadParameters(IEnumerable<KeyValuePair<string, StringValues>> source)
    {
        try
        {
            return AccountAuthorizationRequest.Parse(
                source.Where(pair => !AccountAuthorizationRequest.IsFormField(pair.Key))
                    .Select(pair => new KeyValuePair<string, string?>(pair.Key, Join(pair.Value)))).Parameters;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string Join(StringValues values) => StringValues.IsNullOrEmpty(values) ? string.Empty : values.ToString()!;
}
