using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RunX.Identity.Domain;

namespace RunX.Admin;

/// <summary>
/// JSON-маршрут <c>POST /runx/public/register</c> для страницы сайта: регистрация аккаунта RunX
/// через <see cref="RegistrationService"/> модуля Identity, тем же путём, что привязка из RunX Link.
/// Ник, пароль и email проверяет Identity; хеширование пароля делает Identity. Публичный, без
/// входа; отвечает только на имени сервера RunX. В журнал попадает только факт регистрации и код
/// результата: пароль, email, ник и адрес клиента не записываются.
/// </summary>
public static class PublicRegisterEndpoint
{
    /// <summary>Путь маршрута на сервере RunX.</summary>
    public const string Path = "/runx/public/register";

    /// <summary>Наибольший размер тела: ник, пароль и адрес занимают доли килобайта.</summary>
    public const int MaxBodyBytes = 4 * 1024;

    /// <summary>Категория журнала публичных маршрутов.</summary>
    public const string LogCategory = "RunX.Admin.PublicApi";

    private const string LogTemplate = "Публичная регистрация аккаунта RunX: {Result}";

    /// <summary>
    /// Обрабатывает регистрацию. Предварительный запрос браузера (<c>OPTIONS</c> с заголовками
    /// CORS) обрабатывает механизм CORS раньше и сюда не доходит; прочий <c>OPTIONS</c> отвечает 204.
    /// </summary>
    public static async Task<IResult> HandleAsync(
        HttpContext context,
        RegistrationService registration,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(loggerFactory);

        var logger = loggerFactory.CreateLogger(LogCategory);

        context.Response.Headers.CacheControl = "no-store";
        if (HttpMethods.IsOptions(context.Request.Method))
        {
            return Results.NoContent();
        }

        PublicRegisterRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<PublicRegisterRequest>(context.Request.Body, PublicApiJson.Reading, cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            // Тело больше предела маршрута: Kestrel прекращает чтение, ответ 413 без тела.
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }
        catch (JsonException)
        {
            body = null;
        }

        // Тело не разобралось или ник и пароль в нём не строки: сломана форма, а не значение поля.
        if (body is null || body.Nickname is null || body.Password is null)
        {
            return Failure(PublicApiErrors.InvalidRequest, logger);
        }

        // Отсутствующий email превращается в пустую строку: Identity отклоняет пустой адрес,
        // а не регистрирует аккаунт без него.
        var result = await registration.RegisterAsync(body.Nickname, body.Password, body.Email ?? string.Empty, cancellationToken);
        if (result.IsSuccess)
        {
            logger.LogInformation(LogTemplate, "ok");
            return Results.Json(PublicApiReply.Success, PublicApiJson.Writing, statusCode: StatusCodes.Status201Created);
        }

        return Failure(PublicApiErrors.Code(result.Error!.Value), logger);
    }

    private static IResult Failure(string code, ILogger logger)
    {
        logger.LogInformation(LogTemplate, code);
        return Results.Json(PublicApiErrors.Failure(code), PublicApiJson.Writing, statusCode: StatusCodes.Status400BadRequest);
    }
}
