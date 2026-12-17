using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Полезная нагрузка кода привязки консоли: самодостаточная, сервер ничего не хранит.
/// Проверяются подпись, срок, тип и состояние аккаунта. Поле <c>aud</c> кода заполнителя:
/// идентификатор клиента консоль присылает при обмене, он попадает в выданные токены.
/// </summary>
/// <param name="Iss">Издатель: признак кода привязки RunX.</param>
/// <param name="Sub">Идентификатор аккаунта для консоли (NaID).</param>
/// <param name="Aud">Аудитория кода: заполнитель до обмена.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Jti">Уникальный идентификатор кода.</param>
/// <param name="Typ">Тип токена: <c>link_code</c>.</param>
/// <param name="AccountId">Внутренний идентификатор аккаунта RunX: по нему обмен находит аккаунт.</param>
public sealed record AccountLinkCodeClaims(
    [property: JsonPropertyName("iss")] string Iss,
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("aud")] string Aud,
    [property: JsonPropertyName("exp")] long Exp,
    [property: JsonPropertyName("iat")] long Iat,
    [property: JsonPropertyName("jti")] string Jti,
    [property: JsonPropertyName("typ")] string Typ,
    [property: JsonPropertyName(AccountTokenSubject.AccountIdClaim)] string AccountId);
