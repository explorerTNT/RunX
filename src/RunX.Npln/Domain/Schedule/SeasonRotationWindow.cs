namespace RunX.Npln.Domain;

/// <summary>Сезон: окно и строка таблицы сезонов игры (идентификаторы от 0 до 9).</summary>
public sealed record SeasonRotationWindow(RotationWindow Window, int SeasonId);
