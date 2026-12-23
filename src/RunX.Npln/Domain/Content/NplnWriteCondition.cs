namespace RunX.Npln.Domain.Content;

/// <summary>
/// Условие записи. Существует (или нет) ли документ к моменту записи, и совпадает ли его update_time
/// с присланным: игра меняет заказы и награды только у той версии документа, которую прочла.
/// </summary>
public sealed record NplnWriteCondition(bool? Exists, DateTimeOffset? UpdatedAt);
