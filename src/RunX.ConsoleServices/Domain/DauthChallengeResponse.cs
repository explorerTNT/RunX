namespace RunX.ConsoleServices.Domain;

/// <summary>Ответ на запрос вызова dauth.</summary>
/// <param name="Challenge">Вызов в base64url без дополнения: 35 байт.</param>
/// <param name="Data">Данные вызова в base64url без дополнения: 16 байт.</param>
public sealed record DauthChallengeResponse(string Challenge, string Data);
