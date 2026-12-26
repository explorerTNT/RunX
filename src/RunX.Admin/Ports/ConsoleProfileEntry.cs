namespace RunX.Admin.Ports;

/// <summary>
/// Запись профиля консоли, которую отдаёт источник (службы консоли): привязка к аккаунту RunX
/// и времена. Внешние идентификаторы профиля, аккаунты устройства из запросов консоли и её поля
/// в запись не попадают.
/// </summary>
/// <param name="AccountId">Идентификатор аккаунта RunX в форме панели или null, пока профиль не привязан.</param>
/// <param name="CreatedAt">Время создания профиля (UTC).</param>
/// <param name="LastSeenAt">Время последнего успешного входа или запроса консоли (UTC) или null, если отметки нет.</param>
public sealed record ConsoleProfileEntry(Guid? AccountId, DateTimeOffset CreatedAt, DateTimeOffset? LastSeenAt);
