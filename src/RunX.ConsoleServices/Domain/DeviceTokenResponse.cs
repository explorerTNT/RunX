namespace RunX.ConsoleServices.Domain;

/// <summary>Ответ на запрос одного токена устройства (версии API v5-v7).</summary>
/// <param name="ExpiresIn">Срок действия в секундах.</param>
/// <param name="DeviceAuthToken">Токен устройства, JWT RS256.</param>
public sealed record DeviceTokenResponse(long ExpiresIn, string DeviceAuthToken);
