namespace RunX.ConsoleServices.Domain;

/// <summary>Ответ на запрос нескольких edge-токенов (версия API v8).</summary>
/// <param name="Results">Токены в порядке запроса.</param>
public sealed record EdgeTokenResults(IReadOnlyList<EdgeTokenResult> Results);
