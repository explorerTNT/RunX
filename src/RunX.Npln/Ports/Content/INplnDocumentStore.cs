using RunX.Npln.Domain.Content;

namespace RunX.Npln.Ports.Content;

/// <summary>
/// Общее хранилище документов служб записей игрока. Пока документы лежат в памяти процесса,
/// позже порт закроет PostgreSQL, поэтому каждая операция атомарна и принимает токен отмены.
/// Хранилище не знает правил игры: проверку записи выполняет домен, хранилище применяет готовый план.
/// </summary>
public interface INplnDocumentStore
{
    /// <summary>Документ по пути или null, если его нет.</summary>
    Task<NplnStoredDocument?> FindAsync(NplnDocumentArea area, string path, CancellationToken cancellationToken);

    /// <summary>Запись документа игрока целиком: документ, вложение и владелец публикации площади.</summary>
    Task<NplnDocumentEntry> EntryAsync(string path, CancellationToken cancellationToken);

    /// <summary>Документы игрока по структурированному запросу.</summary>
    Task<NplnQuery.Outcome> QueryAsync(NplnQuery query, CancellationToken cancellationToken);

    /// <summary>Фиксация записей: применяется целиком или отклоняется целиком.</summary>
    Task<NplnCommitPlan> CommitAsync(string caller, IReadOnlyList<NplnDocumentWrite> writes, CancellationToken cancellationToken);

    /// <summary>
    /// Изменение документа одним шагом. Функция получает текущий документ (null, если его нет) и момент
    /// времени и возвращает новый документ либо null, если менять ничего не нужно. Время создания
    /// у существующего документа сохраняется. Возвращается документ после изменения.
    /// </summary>
    Task<NplnStoredDocument?> ModifyAsync(NplnDocumentArea area, string path, Func<NplnStoredDocument?, DateTimeOffset, NplnStoredDocument?> change, CancellationToken cancellationToken);

    /// <summary>Удаление документа вместе с вложением. Возвращает истину, если документ был.</summary>
    Task<bool> RemoveAsync(NplnDocumentArea area, string path, CancellationToken cancellationToken);
}
