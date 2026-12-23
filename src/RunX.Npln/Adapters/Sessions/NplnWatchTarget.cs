namespace RunX.Npln.Adapters.Sessions;

/// <summary>Цель наблюдения KeepUserSession: коллекция с префиксом или перечень документов. Игра узнаёт её по идентификатору в изменениях.</summary>
public sealed class NplnWatchTarget(string id, string collection, IReadOnlyList<string> documents)
{
    public string Id { get; } = id;

    /// <summary>Пусто, если цель перечисляет документы.</summary>
    public string Collection { get; } = collection;

    public IReadOnlyList<string> Documents { get; } = documents;

    public bool Watches(string documentName) =>
        (Collection.Length > 0 && documentName.StartsWith(Collection + "/", StringComparison.Ordinal))
        || Documents.Contains(documentName);
}
