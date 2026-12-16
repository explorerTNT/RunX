using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Полезная нагрузка долгоживущих токенов сервера аккаунтов: обновления (<c>na_refresh</c>)
/// и сессии (<c>session_token</c>). Они самодостаточные: сервер проверяет подпись и срок
/// и ничего не хранит, поэтому сессия консоли переживает перезапуск и действует, пока
/// не истекла. Адрес набора ключей в заголовок не попадает: токены проверяет только сервер.
/// </summary>
/// <param name="Iss">Издатель.</param>
/// <param name="Sub">Идентификатор аккаунта для консоли (NaID).</param>
/// <param name="Aud">Идентификатор клиента OAuth.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
/// <param name="Typ">Тип токена: <c>na_refresh</c> или <c>session_token</c>.</param>
/// <param name="Nonce">Значение <c>nonce</c> из запроса авторизации или null.</param>
/// <param name="AccountId">Внутренний идентификатор аккаунта RunX: по нему обмен находит аккаунт.</param>
public sealed record AccountCredentialClaims(
    [property: JsonPropertyName("iss")] string Iss,
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("aud")] string Aud,
    [property: JsonPropertyName("exp")] long Exp,
    [property: JsonPropertyName("iat")] long Iat,
    [property: JsonPropertyName("jti")] string Jti,
    [property: JsonPropertyName("typ")] string Typ,
    [property: JsonPropertyName("nonce"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nonce,
    [property: JsonPropertyName(AccountTokenSubject.AccountIdClaim)] string AccountId);
