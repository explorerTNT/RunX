namespace RunX.Npln.Domain.Content;

/// <summary>Код повтора битвы: какой документ он открывает и кто его зарегистрировал.</summary>
public sealed record NplnReplayCode(string Code, string Path, string Owner, DateTimeOffset Created);
