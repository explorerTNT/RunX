using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт журнала аудита: запись действий администраторов и чтение записей для страницы аудита.
/// Журнал append-only: записи не изменяются и не удаляются по запросу из панели.
/// </summary>
public interface IAuditLog
{
    /// <summary>Сохраняет запись, присваивая ей номер. <see cref="AuditEntry.Id"/> игнорируется.</summary>
    Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken);

    /// <summary>Возвращает страницу записей по фильтру, от новых к старым.</summary>
    Task<Page<AuditEntry>> QueryAsync(AuditFilter filter, PageRequest page, CancellationToken cancellationToken);
}
