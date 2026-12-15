namespace RunX.ConsoleServices.Domain;

/// <summary>Один токен устройства в ответе версии API v8.</summary>
/// <param name="ClientId">Идентификатор клиента из запроса.</param>
/// <param name="DeviceAuthToken">Токен устройства, JWT RS256.</param>
/// <param name="ExpiresIn">Срок действия в секундах.</param>
public sealed record DeviceTokenResult(string ClientId, string DeviceAuthToken, long ExpiresIn);
