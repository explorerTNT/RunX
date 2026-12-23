using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Полезная нагрузка идентификатора аккаунта сервера аккаунтов (<c>id_token</c>):
/// его консоль передаёт серверу аккаунтов консоли при привязке. Срок действия 15 минут.
/// </summary>
/// <param name="Iss">Издатель.</param>
/// <param name="Sub">Идентификатор аккаунта для консоли (NaID).</param>
/// <param name="Aud">Идентификатор клиента OAuth.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
/// <param name="Nonce">Значение <c>nonce</c> из запроса авторизации или null.</param>
/// <param name="AccessTokenHash">Поле <c>at_hash</c>: привязка к токену доступа.</param>
/// <param name="Typ">Тип токена: <c>id_token</c>.</param>
/// <param name="Country">Страна аккаунта: код ISO 3166-1 alpha-2.</param>
/// <param name="AccountId">Внутренний идентификатор аккаунта RunX: по нему привязка находит аккаунт.</param>
/// <param name="CodeHash">Поле <c>c_hash</c>: привязка к коду авторизации. Заполняется только в идентификаторе
/// гибридного ответа, где код и идентификатор выдаются вместе.</param>
public sealed record AccountIdTokenClaims(
    [property: JsonPropertyName("iss")] string Iss,
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("aud")] string Aud,
    [property: JsonPropertyName("exp")] long Exp,
    [property: JsonPropertyName("iat")] long Iat,
    [property: JsonPropertyName("jti")] string Jti,
    [property: JsonPropertyName("nonce"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nonce,
    [property: JsonPropertyName("at_hash")] string AccessTokenHash,
    [property: JsonPropertyName("typ")] string Typ,
    [property: JsonPropertyName("country")] string Country,
    [property: JsonPropertyName(AccountTokenSubject.AccountIdClaim)] string AccountId,
    [property: JsonPropertyName("c_hash"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CodeHash = null);
