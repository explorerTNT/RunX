using Nn.Npln.Common;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain.Content;
using FieldMatch = Nn.Npln.Ugcstore.V1.StructuredQuery.Types.FieldFilter;
using FieldOrder = Nn.Npln.Ugcstore.V1.StructuredQuery.Types.Order;
using Unary = Nn.Npln.Ugcstore.V1.StructuredQuery.Types.UnaryFilter;

namespace RunX.Npln.Adapters.Content;

/// <summary>Перевод структурированного запроса ugcstore в запрос домена.</summary>
public static class NplnQueryCodec
{
    public static NplnQuery Read(StructuredQuery? query, string parent) => query is null
        ? new NplnQuery { Parent = parent }
        : new NplnQuery
        {
            Parent = parent,
            From = query.From.Select(collection => new NplnQuery.Collection(collection.CollectionId, collection.AllDescendants)).ToArray(),
            Where = ReadFilter(query.Where),
            OrderBy = query.OrderBy.Select(order => new NplnQuery.Ordering(order.Field?.FieldPath ?? string.Empty, order.Direction == FieldOrder.Types.Direction.Descending)).ToArray(),
            Limit = query.Limit,
            Offset = query.Offset,
            StartAt = ReadCursor(query.StartAt),
            EndAt = ReadCursor(query.EndAt),
            Projection = query.Select?.Fields.Select(field => field.FieldPath).ToArray() ?? [],
        };

    private static NplnQuery.Cursor? ReadCursor(Cursor? cursor) => cursor is null ? null : new NplnQuery.Cursor(cursor.Values.Select(NplnValueCodec.Read).ToArray(), cursor.Before);

    private static NplnQuery.Filter? ReadFilter(StructuredQuery.Types.Filter? filter) => filter switch
    {
        null => null,
        { FilterTypeCase: StructuredQuery.Types.Filter.FilterTypeOneofCase.CompositeFilter } composite => new NplnQuery.Filter.All(
            composite.CompositeFilter.Filters.Select(ReadFilter).OfType<NplnQuery.Filter>().ToArray()),
        { FilterTypeCase: StructuredQuery.Types.Filter.FilterTypeOneofCase.FieldFilter } field => new NplnQuery.Filter.Match(
            field.FieldFilter.Field?.FieldPath ?? string.Empty,
            Comparison(field.FieldFilter.Op),
            NplnValueCodec.Read(field.FieldFilter.Value)),
        { FilterTypeCase: StructuredQuery.Types.Filter.FilterTypeOneofCase.UnaryFilter } unary when unary.UnaryFilter.Op == Unary.Types.Operator.IsNull => new NplnQuery.Filter.IsNull(unary.UnaryFilter.Field?.FieldPath ?? string.Empty),
        { FilterTypeCase: StructuredQuery.Types.Filter.FilterTypeOneofCase.UnaryFilter } unary when unary.UnaryFilter.Op == Unary.Types.Operator.IsNan => new NplnQuery.Filter.IsNaN(unary.UnaryFilter.Field?.FieldPath ?? string.Empty),
        _ => null,
    };

    /// <summary>Незаданный оператор превращается в сравнение, которое не подходит ни одному документу.</summary>
    private static NplnQuery.Comparison Comparison(FieldMatch.Types.Operator kind) => kind switch
    {
        FieldMatch.Types.Operator.LessThan => NplnQuery.Comparison.LessThan,
        FieldMatch.Types.Operator.LessThanOrEqual => NplnQuery.Comparison.LessOrEqual,
        FieldMatch.Types.Operator.GreaterThan => NplnQuery.Comparison.Greater,
        FieldMatch.Types.Operator.GreaterThanOrEqual => NplnQuery.Comparison.GreaterOrEqual,
        FieldMatch.Types.Operator.Equal => NplnQuery.Comparison.Equal,
        FieldMatch.Types.Operator.NotEqual => NplnQuery.Comparison.NotEqual,
        FieldMatch.Types.Operator.ArrayContains => NplnQuery.Comparison.ArrayContains,
        FieldMatch.Types.Operator.In => NplnQuery.Comparison.In,
        FieldMatch.Types.Operator.ArrayContainsAny => NplnQuery.Comparison.ArrayContainsAny,
        FieldMatch.Types.Operator.NotIn => NplnQuery.Comparison.NotIn,
        _ => NplnQuery.Comparison.None,
    };
}
