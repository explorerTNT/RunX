namespace RunX.ConsoleServices.Domain;

/// <summary>Тело ответа с ошибками dauth и aauth.</summary>
/// <param name="Errors">Ошибки.</param>
public sealed record ErrorResponse(IReadOnlyList<ConsoleError> Errors);
