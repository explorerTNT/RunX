namespace RunX.Npln.Domain;

/// <summary>Один режим в слоте versus: правило от 1 до 4 и ровно две стадии.</summary>
public sealed record ModeRotation(int Rule, IReadOnlyList<int> Stages);
