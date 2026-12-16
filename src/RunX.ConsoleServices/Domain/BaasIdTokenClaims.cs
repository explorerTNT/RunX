using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Полезная нагрузка идентификатора пользователя BaaS (<c>idToken</c>): его консоль
/// передаёт игровым серверам. Блок <c>nintendo</c> есть только при входе с токеном
/// приложения.
/// </summary>
/// <param name="Sub">Идентификатор пользователя консоли.</param>
/// <param name="Aud">Аудитория: публичный идентификатор клиента BaaS.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Iss">Издатель.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
/// <param name="Typ">Тип токена: <c>id_token</c>.</param>
/// <param name="DeviceAccountId">Поле <c>bs:did</c>: аккаунт устройства, под которым выполнен вход.</param>
/// <param name="Nintendo">Сведения о приложении из токена приложения или null.</param>
public sealed record BaasIdTokenClaims(
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("aud")] string Aud,
    [property: JsonPropertyName("exp")] long Exp,
    [property: JsonPropertyName("iat")] long Iat,
    [property: JsonPropertyName("iss")] string Iss,
    [property: JsonPropertyName("jti")] string Jti,
    [property: JsonPropertyName("typ")] string Typ,
    [property: JsonPropertyName("bs:did")] string DeviceAccountId,
    [property: JsonPropertyName("nintendo"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] BaasApplicationClaims? Nintendo);
