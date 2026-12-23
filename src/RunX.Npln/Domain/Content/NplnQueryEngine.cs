namespace RunX.Npln.Domain.Content;

/// <summary>
/// Выполнение структурированного запроса по документам. Отбор идёт по коллекциям, фильтру и наличию
/// полей порядка (документ без поля порядка в результат не попадает), затем порядок, курсоры,
/// смещение, предел и проекция.
/// </summary>
public static class NplnQueryEngine
{
    public static NplnQuery.Outcome Run(NplnQuery query, IEnumerable<NplnStoredDocument> documents)
    {
        // Запрос без коллекций охватывает всё под родителем. Без родителя он не именует ни одной коллекции.
        if (query.From.Count == 0 && query.Parent.Length == 0)
        {
            throw NplnContentException.InvalidArgument("a structured query is required");
        }

        var selected = new List<NplnStoredDocument>();
        foreach (var document in documents)
        {
            if (InCollections(document.Path, query) && Matches(query.Where, document.Fields) && HasOrderFields(document, query))
            {
                selected.Add(document);
            }
        }

        selected = selected
            .OrderBy(document => document, Comparer<NplnStoredDocument>.Create((left, right) => CompareOrder(left, right, query)))
            .ToList();
        if (query.StartAt is { } start)
        {
            // Начало: после курсора, а при before включительно.
            selected.RemoveAll(document => Position(document, start, query) < 0 || (Position(document, start, query) == 0 && !start.Before));
        }

        if (query.EndAt is { } end)
        {
            // Конец: до курсора, а без before включительно.
            selected.RemoveAll(document => Position(document, end, query) > 0 || (Position(document, end, query) == 0 && end.Before));
        }

        var skipped = Math.Min(Math.Max(query.Offset, 0), selected.Count);
        var limit = query.Limit is int requested && requested >= 0 && requested < NplnContentLimits.QueryResults
            ? requested
            : NplnContentLimits.QueryResults;
        var page = selected.Skip(skipped).Take(limit).ToList();
        var projection = query.Projection;
        return new NplnQuery.Outcome(
            projection.Count == 0 ? page : page.Select(document => document with { Fields = NplnFieldPaths.Keep(document.Fields, projection) }).ToArray(),
            skipped);
    }

    /// <summary>Документ лежит в запрошенных коллекциях под родителем: чётное число сегментов, коллекция своя.</summary>
    private static bool InCollections(string path, NplnQuery query)
    {
        if (query.From.Count == 0)
        {
            return InParent(path, query.Parent);
        }

        return query.From.Any(collection => InCollection(path, query.Parent, collection));
    }

    private static bool InParent(string path, string parent) => parent.Length == 0 || path.StartsWith(parent + "/", StringComparison.Ordinal);

    private static bool InCollection(string path, string parent, NplnQuery.Collection collection)
    {
        if (!InParent(path, parent))
        {
            return false;
        }

        var segments = path[(parent.Length == 0 ? 0 : parent.Length + 1)..].Split('/');
        if (segments.Length < 2 || segments.Length % 2 != 0)
        {
            return false;
        }

        return collection.AllDescendants ? segments[^2] == collection.Id : segments.Length == 2 && segments[0] == collection.Id;
    }

    private static bool HasOrderFields(NplnStoredDocument document, NplnQuery query) =>
        query.OrderBy.All(order => order.Field == NplnQuery.Name || NplnFieldPaths.Find(document.Fields, order.Field) is not null);

    private static bool Matches(NplnQuery.Filter? filter, NplnValue.Map fields) => filter switch
    {
        null => true,
        NplnQuery.Filter.All all => all.Filters.All(part => Matches(part, fields)),
        NplnQuery.Filter.IsNull isNull => NplnFieldPaths.Find(fields, isNull.Field) is NplnValue.Null,
        NplnQuery.Filter.IsNaN isNaN => NplnValueOrder.IsNaN(NplnFieldPaths.Find(fields, isNaN.Field)),
        NplnQuery.Filter.Match match => MatchesComparison(match, fields),
        _ => false,
    };

    private static bool MatchesComparison(NplnQuery.Filter.Match match, NplnValue.Map fields)
    {
        var value = NplnFieldPaths.Find(fields, match.Field);
        if (value is null)
        {
            return false;
        }

        var order = NplnValueOrder.Compare(value, match.Value);
        var sameKind = NplnValueOrder.Rank(value) == NplnValueOrder.Rank(match.Value);
        return match.Operator switch
        {
            NplnQuery.Comparison.LessThan => sameKind && order < 0,
            NplnQuery.Comparison.LessOrEqual => sameKind && order <= 0,
            NplnQuery.Comparison.Greater => sameKind && order > 0,
            NplnQuery.Comparison.GreaterOrEqual => sameKind && order >= 0,
            NplnQuery.Comparison.Equal => order == 0,
            NplnQuery.Comparison.NotEqual => order != 0,
            NplnQuery.Comparison.ArrayContains => Contains(value as NplnValue.Array, match.Value),
            NplnQuery.Comparison.In => Contains(match.Value as NplnValue.Array, value),
            NplnQuery.Comparison.NotIn => !Contains(match.Value as NplnValue.Array, value),
            NplnQuery.Comparison.ArrayContainsAny => (match.Value as NplnValue.Array)?.Items.Any(wanted => Contains(value as NplnValue.Array, wanted)) == true,
            _ => false,
        };
    }

    private static bool Contains(NplnValue.Array? array, NplnValue value) => array?.Items.Any(item => NplnValueOrder.Compare(item, value) == 0) == true;

    private static int CompareOrder(NplnStoredDocument left, NplnStoredDocument right, NplnQuery query)
    {
        foreach (var order in query.OrderBy)
        {
            var result = NplnValueOrder.Compare(Key(left, order.Field), Key(right, order.Field));
            if (result != 0)
            {
                return order.Descending ? -result : result;
            }
        }

        return string.CompareOrdinal(left.Path, right.Path);
    }

    /// <summary>Положение документа относительно курсора: до него отрицательно, после положительно.</summary>
    private static int Position(NplnStoredDocument document, NplnQuery.Cursor cursor, NplnQuery query)
    {
        var shared = Math.Min(cursor.Values.Count, query.OrderBy.Count);
        for (var index = 0; index < shared; index++)
        {
            var order = query.OrderBy[index];
            var result = NplnValueOrder.Compare(Key(document, order.Field), cursor.Values[index]);
            if (result != 0)
            {
                return order.Descending ? -result : result;
            }
        }

        return 0;
    }

    private static NplnValue? Key(NplnStoredDocument document, string field) =>
        field == NplnQuery.Name ? new NplnValue.Reference(document.Path) : NplnFieldPaths.Find(document.Fields, field);
}
