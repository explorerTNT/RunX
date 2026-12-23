using System.Globalization;
using Google.Protobuf;
using Nn.Npln.Common;
using Value = Nn.Npln.Common.Value;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Значения nn.npln.common.Value. Игра падает (2162-0001) на документе с полем без конкретного типа,
/// поэтому каждое поле документов сессий собирается только этими конструкторами.
/// Опубликованные значения не меняются на месте: любое изменение строит новый объект.
/// </summary>
public static class NplnValues
{
    public static Value Text(string text) => new() { StringValue = text };

    public static Value Number(long number) => new() { IntegerValue = number };

    public static Value Flag(bool value) => new() { BooleanValue = value };

    public static Value Bytes(ByteString bytes) => new() { BytesValue = bytes };

    public static Value Moment(DateTimeOffset moment) => new() { TimestampValue = Google.Protobuf.WellKnownTypes.Timestamp.FromDateTimeOffset(moment) };

    public static Value List(IReadOnlyList<Value> items) => new() { ArrayValue = new ArrayValue { Values = { items } } };

    public static Value Map(IReadOnlyDictionary<string, Value> fields)
    {
        var map = new MapValue();
        foreach (var (key, value) in fields)
        {
            map.Fields[key] = value;
        }

        return new Value { MapValue = map };
    }

    public static Value EmptyMap() => new() { MapValue = new MapValue() };

    public static Value? At(MapValue? map, string key) => map is not null && map.Fields.TryGetValue(key, out var value) ? value : null;

    public static string TextOf(MapValue? map, string key) => At(map, key) is { ValueTypeCase: Value.ValueTypeOneofCase.StringValue } value ? value.StringValue : string.Empty;

    public static long NumberOf(MapValue? map, string key) => At(map, key) is { ValueTypeCase: Value.ValueTypeOneofCase.IntegerValue } value ? value.IntegerValue : 0;

    public static bool FlagOf(MapValue? map, string key) => At(map, key) is { ValueTypeCase: Value.ValueTypeOneofCase.BooleanValue } value && value.BooleanValue;

    public static MapValue? MapOf(MapValue? map, string key) => At(map, key) is { ValueTypeCase: Value.ValueTypeOneofCase.MapValue } value ? value.MapValue : null;

    /// <summary>Текст скалярного значения: строки, целого и логического. Пусто для остальных типов.</summary>
    public static string ScalarText(Value? value) => value?.ValueTypeCase switch
    {
        Value.ValueTypeOneofCase.StringValue => value.StringValue,
        Value.ValueTypeOneofCase.IntegerValue => value.IntegerValue.ToString(CultureInfo.InvariantCulture),
        Value.ValueTypeOneofCase.BooleanValue => value.BooleanValue ? "true" : "false",
        _ => string.Empty,
    };

    /// <summary>Новая карта: поля basis, поверх которых положены поля overlay. Аргументы не меняются.</summary>
    public static MapValue Merge(MapValue? basis, MapValue? overlay)
    {
        var merged = new MapValue();
        if (basis is not null)
        {
            merged.Fields.Add(basis.Fields);
        }

        if (overlay is not null)
        {
            foreach (var (key, value) in overlay.Fields)
            {
                merged.Fields[key] = value;
            }
        }

        return merged;
    }

    /// <summary>Независимая копия карты.</summary>
    public static MapValue Copy(MapValue? map) => Merge(map, null);
}
