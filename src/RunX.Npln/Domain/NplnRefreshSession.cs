namespace RunX.Npln.Domain;

/// <summary>Кому выдан токен обновления: по нему восстанавливается игрок без нового входа.</summary>
public sealed record NplnRefreshSession(string UserName, string ExternalId, string TenantResourceName);
