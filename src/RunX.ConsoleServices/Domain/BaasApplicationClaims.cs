using System.Text.Json;
using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>Блок <c>nintendo</c> идентификатора пользователя BaaS: сведения о приложении из токена приложения.</summary>
/// <param name="ApplicationId">Поле <c>ai</c>: идентификатор приложения.</param>
/// <param name="ApplicationVersion">Поле <c>av</c>: версия приложения.</param>
/// <param name="IssuedAt">Поле <c>at</c>: время выдачи токена приложения.</param>
/// <param name="EnvironmentId">Поле <c>edi</c>: идентификатор окружения.</param>
public sealed record BaasApplicationClaims(
    [property: JsonPropertyName("ai")] string ApplicationId,
    [property: JsonPropertyName("av")] string ApplicationVersion,
    [property: JsonPropertyName("at")] long IssuedAt,
    [property: JsonPropertyName("edi")] string EnvironmentId)
{
    /// <summary>
    /// Разбирает блок из полезной нагрузки токена приложения без проверки подписи.
    /// Полезная нагрузка консоли в журнал не попадает.
    /// </summary>
    /// <exception cref="FormatException">Токен не разбирается или в нём нет нужных полей.</exception>
    public static BaasApplicationClaims FromToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        JsonElement payload;
        try
        {
            payload = JsonWebToken.Parse(token).Payload;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            throw new FormatException("Токен приложения не разбирается.", exception);
        }

        try
        {
            var nintendo = payload.GetProperty("nintendo");
            return new BaasApplicationClaims(
                nintendo.GetProperty("ai").GetString()!,
                nintendo.GetProperty("av").GetString()!,
                nintendo.GetProperty("at").GetInt64(),
                nintendo.GetProperty("edi").GetString()!);
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new FormatException("В токене приложения нет сведений о приложении.", exception);
        }
    }
}
