namespace RunX.Npln.Domain.Content;

/// <summary>Документ хранилища: путь, поля и времена создания и изменения.</summary>
public sealed record NplnStoredDocument(string Path, NplnValue.Map Fields, DateTimeOffset Created, DateTimeOffset Updated);
