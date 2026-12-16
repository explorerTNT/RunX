using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Полезная нагрузка токена пользователя BaaS: доступ к службе после входа по аккаунту
/// устройства. Порядок полей как у настоящего токена.
/// </summary>
/// <param name="Sub">Идентификатор пользователя консоли: 16 шестнадцатеричных цифр.</param>
/// <param name="Aud">Аудитория: публичный идентификатор клиента BaaS.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Iss">Издатель.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
/// <param name="Typ">Тип токена: <c>token</c>.</param>
/// <param name="GrantType">Поле <c>bs:grt</c>: 2 для токена пользователя.</param>
/// <param name="DeviceAccountId">Поле <c>bs:did</c>: аккаунт устройства, под которым выполнен вход.</param>
/// <param name="Status">Поле <c>bs:sts</c>: коды состояния, как у настоящего токена.</param>
public sealed record BaasUserTokenClaims(
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("aud")] string Aud,
    [property: JsonPropertyName("exp")] long Exp,
    [property: JsonPropertyName("iat")] long Iat,
    [property: JsonPropertyName("iss")] string Iss,
    [property: JsonPropertyName("jti")] string Jti,
    [property: JsonPropertyName("typ")] string Typ,
    [property: JsonPropertyName("bs:grt")] int GrantType,
    [property: JsonPropertyName("bs:did")] string DeviceAccountId,
    [property: JsonPropertyName("bs:sts")] IReadOnlyList<long> Status);
