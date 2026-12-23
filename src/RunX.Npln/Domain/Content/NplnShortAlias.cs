namespace RunX.Npln.Domain.Content;

/// <summary>Короткое имя документа: код, имя ресурса, путь документа и область видимости.</summary>
public sealed record NplnShortAlias(string Code, string Name, string Path, string Scope, string Owner);
