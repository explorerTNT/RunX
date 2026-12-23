namespace RunX.Npln.Domain.Content;

/// <summary>
/// План фиксации: что ответить игре и как изменить хранилище. Строится целиком до первого изменения,
/// поэтому ошибка в любой операции не оставляет следов от остальных.
/// </summary>
public sealed record NplnCommitPlan(DateTimeOffset Committed, IReadOnlyList<NplnCommitPlan.Write> Outcomes, IReadOnlyDictionary<string, NplnDocumentEntry> Changes)
{
    /// <summary>Результат одной операции: новое время изменения документа и результаты преобразований.</summary>
    public sealed record Write(DateTimeOffset Updated, IReadOnlyList<NplnValue> TransformResults);
}
