using System.Text.Json;
using Microsoft.AspNetCore.Http;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// JSON-ответ служб консоли: <c>application/json; charset=utf-8</c> с запретом кеширования
/// (<c>Cache-Control: no-store</c>). Поля сериализуются в snake_case, как в протоколе.
/// </summary>
public sealed class ConsoleJsonResult(object body, int statusCode) : IResult, IStatusCodeHttpResult
{
    /// <summary>Тип содержимого JSON-ответов.</summary>
    public const string JsonContentType = "application/json; charset=utf-8";

    /// <inheritdoc />
    public int? StatusCode => statusCode;

    /// <inheritdoc />
    public async Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(body);

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.Headers.CacheControl = "no-store";
        httpContext.Response.ContentType = JsonContentType;
        await JsonSerializer.SerializeAsync(httpContext.Response.Body, body, ConsoleJson.Options);
    }
}
