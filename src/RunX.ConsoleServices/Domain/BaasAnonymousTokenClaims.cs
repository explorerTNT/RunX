using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Полезная нагрузка анонимного токена BaaS: доступ к службе от имени консоли без
/// пользователя. Порядок полей как у настоящего токена.
/// </summary>
/// <param name="Sub">Субъект: публичный идентификатор клиента BaaS.</param>
/// <param name="Aud">Аудитория: тот же идентификатор клиента.</param>
/// <param name="Status">Поле <c>bs:sts</c>: коды состояния, как у настоящего токена.</param>
/// <param name="Nintendo">Блок сведений о консоли.</param>
/// <param name="Iss">Издатель.</param>
/// <param name="Typ">Тип токена: <c>token</c>.</param>
/// <param name="GrantType">Поле <c>bs:grt</c>: 1 для анонимного токена.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
public sealed record BaasAnonymousTokenClaims(
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("aud")] string Aud,
    [property: JsonPropertyName("bs:sts")] IReadOnlyList<long> Status,
    [property: JsonPropertyName("nintendo")] BaasTokenDevice Nintendo,
    [property: JsonPropertyName("iss")] string Iss,
    [property: JsonPropertyName("typ")] string Typ,
    [property: JsonPropertyName("bs:grt")] int GrantType,
    [property: JsonPropertyName("exp")] long Exp,
    [property: JsonPropertyName("iat")] long Iat,
    [property: JsonPropertyName("jti")] string Jti);
