using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Полезная нагрузка токена доступа сервера аккаунтов: его консоль предъявляет профилю
/// (<c>users/me</c>). Срок действия 15 минут.
/// </summary>
/// <param name="Iss">Издатель.</param>
/// <param name="Sub">Идентификатор аккаунта для консоли (NaID).</param>
/// <param name="Aud">Идентификатор клиента OAuth.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
/// <param name="Typ">Тип токена: <c>token</c>.</param>
/// <param name="GrantType">Поле <c>ac:grt</c>: способ выдачи.</param>
/// <param name="Scopes">Поле <c>ac:scp</c>: коды прав.</param>
/// <param name="AccountId">Внутренний идентификатор аккаунта RunX: по нему профиль находит аккаунт.</param>
public sealed record AccountAccessTokenClaims(
    [property: JsonPropertyName("iss")] string Iss,
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("aud")] string Aud,
    [property: JsonPropertyName("exp")] long Exp,
    [property: JsonPropertyName("iat")] long Iat,
    [property: JsonPropertyName("jti")] string Jti,
    [property: JsonPropertyName("typ")] string Typ,
    [property: JsonPropertyName("ac:grt")] int GrantType,
    [property: JsonPropertyName("ac:scp")] IReadOnlyList<int> Scopes,
    [property: JsonPropertyName(AccountTokenSubject.AccountIdClaim)] string AccountId);
