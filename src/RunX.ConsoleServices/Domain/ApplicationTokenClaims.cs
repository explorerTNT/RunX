namespace RunX.ConsoleServices.Domain;

/// <summary>Полезная нагрузка токена приложения aauth.</summary>
/// <param name="Sub">Идентификатор приложения из запроса.</param>
/// <param name="Exp">Срок действия, секунды Unix.</param>
/// <param name="Iat">Время выдачи, секунды Unix.</param>
/// <param name="Iss">Издатель: <c>aauth-lp1.ndas.srv.nintendo.net</c>.</param>
/// <param name="Jti">Уникальный идентификатор токена.</param>
/// <param name="Nintendo">Блок данных приложения.</param>
public sealed record ApplicationTokenClaims(
    string Sub,
    long Exp,
    long Iat,
    string Iss,
    string Jti,
    ApplicationTokenNintendo Nintendo);
