using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Единый вход сервера аккаунтов: <c>POST /connect/1.0.0/authorize</c> с токеном доступа
/// в заголовке <c>Authorization</c>. Так консоль получает код авторизации для системного
/// апплета (лицензии, приложение Nintendo Switch Online, страница профиля) без страницы
/// входа: аккаунт уже известен из токена. Параметры запроса берутся из строки запроса,
/// формы или объекта JSON: какой вид посылает консоль, выясняется по журналу отладки.
/// Ответ 302 с адресом возврата консоли; вид адреса выбирает <see cref="AccountSingleSignOnCallback"/>.
/// Значение токена и параметр <c>state</c> в журнал не попадают.
/// </summary>
internal static class AccountSingleSignOn
{
    /// <summary>Выполняет единый вход и собирает ответ.</summary>
    /// <param name="context">Контекст запроса.</param>
    /// <param name="accessToken">Токен доступа из заголовка.</param>
    /// <param name="authorizations">Выдача кодов авторизации.</param>
    /// <param name="reader">Проверка токена.</param>
    public static async Task<IResult> RespondAsync(
        HttpContext context,
        string accessToken,
        AccountAuthorizationService authorizations,
        AccountTokenReader reader,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrEmpty(accessToken);
        ArgumentNullException.ThrowIfNull(authorizations);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(loggerFactory);

        // Сначала токен: каким бы ни было тело, чужой токен получает один и тот же отказ.
        AccountTokenSubject subject;
        try
        {
            subject = reader.ReadVerified(accessToken, AccountTokenIssuer.TokenType);
        }
        catch (FormatException)
        {
            return ConsoleResponses.Json(AccountOAuthError.Token(), StatusCodes.Status401Unauthorized);
        }

        AccountAuthorizationRequest request;
        try
        {
            request = AccountAuthorizationRequest.ParseSingleSignOn(await ParametersAsync(context, cancellationToken));
        }
        catch (FormatException)
        {
            return Denied();
        }

        var result = await authorizations.AuthorizeAsync(subject, request, cancellationToken);
        if (!result.Granted)
        {
            return Denied();
        }

        // Заголовок задаётся строкой без разбора адреса: класс Uri нормализует неизвестную схему консоли.
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers[Microsoft.Net.Http.Headers.HeaderNames.Location] =
            AccountSingleSignOnCallback.Location(result.Code!, result.CodeValue!, result.IdToken);
        loggerFactory.CreateLogger(ConsoleEndpointFilter.Category).LogDebug(
            "Единый вход: клиент {ClientId}, адрес возврата в виде {Form}",
            request.ClientId,
            AccountSingleSignOnCallback.FormOf(request.ClientId) == AccountRedirectForm.Fragment ? "фрагмент" : "строка запроса");
        return Results.StatusCode(StatusCodes.Status302Found);
    }

    // Параметры одного уровня из строки запроса и тела (форма или объект JSON со строковыми полями).
    // Тело, которое не разобралось, ошибкой не считается: не хватит параметров, ответ будет 400.
    private static async Task<List<KeyValuePair<string, string?>>> ParametersAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var parameters = context.Request.Query
            .Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value.ToString()))
            .ToList();

        if (context.Request.HasFormContentType)
        {
            try
            {
                parameters.AddRange((await context.Request.ReadFormAsync(cancellationToken))
                    .Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value.ToString())));
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or InvalidOperationException)
            {
            }
        }
        else if (context.Request.HasJsonContentType())
        {
            try
            {
                using var document = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: cancellationToken);
                parameters.AddRange(document.RootElement.ValueKind == JsonValueKind.Object
                    ? document.RootElement.EnumerateObject()
                        .Where(property => property.Value.ValueKind == JsonValueKind.String)
                        .Select(property => new KeyValuePair<string, string?>(property.Name, property.Value.GetString()))
                    : []);
            }
            catch (Exception exception) when (exception is JsonException or IOException or InvalidOperationException)
            {
            }
        }

        return parameters;
    }

    private static IResult Denied() => ConsoleResponses.Json(AccountOAuthError.Denied(), StatusCodes.Status400BadRequest);
}
