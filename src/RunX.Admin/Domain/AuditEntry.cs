namespace RunX.Admin.Domain;

/// <summary>
/// Запись аудита: кто, что, над чем и когда. IP-адрес хранится только в минимизированном виде
/// (<paramref name="IpPrefix"/>), полные адреса в журнал не попадают.
/// </summary>
/// <param name="Id">Номер записи. До записи в журнал равен <see cref="UnassignedId"/>.</param>
/// <param name="OccurredAt">Время действия (UTC).</param>
/// <param name="AdminName">Имя администратора, выполнившего действие.</param>
/// <param name="Action">Техническое имя действия из <see cref="AdminActions"/>.</param>
/// <param name="TargetType">Тип объекта из <see cref="AuditTarget"/>.</param>
/// <param name="TargetId">Идентификатор объекта в виде строки.</param>
/// <param name="Details">Необязательные подробности без секретов и персональных данных.</param>
/// <param name="IpPrefix">Минимизированный IP-адрес администратора.</param>
public sealed record AuditEntry(
    long Id,
    DateTimeOffset OccurredAt,
    string AdminName,
    string Action,
    string TargetType,
    string TargetId,
    string? Details,
    string IpPrefix)
{
    /// <summary>Номер записи, которой ещё нет в журнале.</summary>
    public const long UnassignedId = 0;

    /// <summary>Создаёт запись, готовую к сохранению в журнал: номер присвоит журнал.</summary>
    public static AuditEntry Pending(
        DateTimeOffset occurredAt,
        AdminActor actor,
        string action,
        string targetType,
        string targetId,
        string? details) =>
        new(
            UnassignedId,
            occurredAt,
            actor.Name,
            action,
            targetType,
            targetId,
            details,
            actor.IpPrefix);
}
