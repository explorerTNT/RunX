namespace RunX.ConsoleServices.Domain;

/// <summary>Ответ на запрос нескольких токенов устройства (версия API v8).</summary>
/// <param name="Results">Токены в порядке запроса.</param>
public sealed record DeviceTokenResults(IReadOnlyList<DeviceTokenResult> Results);
