namespace RunX.Npln.Domain.Content;

/// <summary>Доступ к полям документа по точечному пути (например, LobbyVersus.IsWatchedAfterFirstBattle).</summary>
public static class NplnFieldPaths
{
    /// <summary>Сегменты пути. Точка внутри сегмента в обратных кавычках не разделяет путь.</summary>
    public static IReadOnlyList<string> Split(string path)
    {
        var parts = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        foreach (var symbol in path)
        {
            if (symbol == '`')
            {
                quoted = !quoted;
            }
            else if (symbol == '.' && !quoted)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(symbol);
            }
        }

        parts.Add(current.ToString());
        return parts;
    }

    /// <summary>Значение по пути или null, если по пути ничего нет.</summary>
    public static NplnValue? Find(NplnValue.Map fields, string path)
    {
        var parts = Split(path);
        NplnValue.Map scope = fields;
        for (var index = 0; index < parts.Count; index++)
        {
            if (!scope.Fields.TryGetValue(parts[index], out var value))
            {
                return null;
            }

            if (index == parts.Count - 1)
            {
                return value;
            }

            if (value is not NplnValue.Map nested)
            {
                return null;
            }

            scope = nested;
        }

        return null;
    }

    /// <summary>Записывает значение по пути, создавая промежуточные словари.</summary>
    public static NplnValue.Map Put(NplnValue.Map fields, string path, NplnValue value)
    {
        var parts = Split(path);
        return PutAt(fields, parts, 0, value);
    }

    /// <summary>Удаляет значение по пути. Отсутствующий путь не меняет словарь.</summary>
    public static NplnValue.Map Remove(NplnValue.Map fields, string path)
    {
        var parts = Split(path);
        return RemoveAt(fields, parts, 0);
    }

    /// <summary>Записывает значение по пути или удаляет поле, если значение null.</summary>
    public static NplnValue.Map Set(NplnValue.Map fields, string path, NplnValue? value) => value is null ? Remove(fields, path) : Put(fields, path, value);

    /// <summary>Новый словарь только с перечисленными путями. Отсутствующие поля пропускаются.</summary>
    public static NplnValue.Map Keep(NplnValue.Map fields, IEnumerable<string> paths)
    {
        var kept = NplnContentValues.NoFields;
        foreach (var path in paths)
        {
            var value = Find(fields, path);
            if (value is not null)
            {
                kept = Put(kept, path, value);
            }
        }

        return kept;
    }

    /// <summary>
    /// Оставляет в документе только поля маски чтения. Без маски документ возвращается целиком.
    /// Маска из одних служебных полей (name, create_time, update_time) даёт документ без полей.
    /// </summary>
    public static NplnStoredDocument Masked(NplnStoredDocument document, IEnumerable<string>? rawPaths)
    {
        var paths = ReadMask(rawPaths);
        if (paths is null)
        {
            return document;
        }

        return document with { Fields = Keep(document.Fields, paths) };
    }

    /// <summary>
    /// Поля маски чтения: null, если маски нет, она пуста или запрашивает всё (пустой путь, звёздочка,
    /// fields). Префикс fields. отбрасывается, служебные поля документа пропускаются.
    /// </summary>
    public static IReadOnlyList<string>? ReadMask(IEnumerable<string>? rawPaths)
    {
        if (rawPaths is null)
        {
            return null;
        }

        List<string>? paths = null;
        var any = false;
        foreach (var raw in rawPaths)
        {
            any = true;
            var path = raw.Trim();
            if (path.Length == 0 || path == "*" || path == "fields" || path == "fields.*")
            {
                return null;
            }

            if (path.StartsWith("fields.", StringComparison.Ordinal))
            {
                path = path["fields.".Length..];
                if (path.Length == 0 || path == "*")
                {
                    return null;
                }
            }

            if (path is "name" or "create_time" or "update_time")
            {
                continue;
            }

            (paths ??= []).Add(path);
        }

        return any ? paths ?? [] : null;
    }

    private static NplnValue.Map PutAt(NplnValue.Map map, IReadOnlyList<string> parts, int index, NplnValue value)
    {
        var key = parts[index];
        if (index == parts.Count - 1)
        {
            return map.With(key, value);
        }

        var nested = map.Get(key) as NplnValue.Map ?? NplnContentValues.NoFields;
        return map.With(key, PutAt(nested, parts, index + 1, value));
    }

    private static NplnValue.Map RemoveAt(NplnValue.Map map, IReadOnlyList<string> parts, int index)
    {
        var key = parts[index];
        if (index == parts.Count - 1)
        {
            return map.Without(key);
        }

        if (map.Get(key) is not NplnValue.Map nested)
        {
            return map;
        }

        return map.With(key, RemoveAt(nested, parts, index + 1));
    }
}
