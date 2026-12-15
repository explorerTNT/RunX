namespace RunX.ConsoleServices.Domain;

/// <summary>Одна ошибка протокола dauth и aauth.</summary>
/// <param name="Code">Код ошибки: четыре цифры.</param>
/// <param name="Message">Текст ошибки.</param>
public sealed record ConsoleError(string Code, string Message);
