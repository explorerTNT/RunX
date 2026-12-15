namespace RunX.ConsoleServices.Domain;

/// <summary>Полезная нагрузка токена устройства dauth.</summary>
/// <param name="Sub">Синтетический субъект токена.</param>
/// <param name="Iss">Издатель: <c>dauth-lp1.ndas.srv.nintendo.net</c>.</param>
/// <param name="Aud">Идентификатор клиента из запроса.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
/// <param name="Nintendo">Блок данных консоли.</param>
public sealed record DeviceTokenClaims(
    string Sub,
    string Iss,
    string Aud,
    long Exp,
    long Iat,
    string Jti,
    DeviceTokenNintendo Nintendo);
