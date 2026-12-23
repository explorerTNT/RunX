namespace RunX.Npln.Domain;

/// <summary>Игрок NPLN: профиль консоли, привязанный к аккаунту RunX, в рамках одного тенанта.</summary>
public sealed record NplnPlayer(string UserName, string AccountName, string ExternalId, string Nickname);
