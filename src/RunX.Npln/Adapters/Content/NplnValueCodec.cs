using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Common;
using RunX.Npln.Domain.Content;
using FieldValue = Nn.Npln.Common.Value;
using NullKind = Google.Protobuf.WellKnownTypes.NullValue;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Перевод значений документа между протоколом nn.npln.common.Value и доменом. Поле без типа
/// (пустой oneof) читается как пустое значение: хранилище не держит полей без типа.
/// </summary>
public static class NplnValueCodec
{
    public static NplnValue Read(FieldValue? value) => value is null ? NplnContentValues.Null : value.ValueTypeCase switch
    {
        FieldValue.ValueTypeOneofCase.NullValue => NplnContentValues.Null,
        FieldValue.ValueTypeOneofCase.BooleanValue => new NplnValue.Flag(value.BooleanValue),
        FieldValue.ValueTypeOneofCase.IntegerValue => new NplnValue.Integer(value.IntegerValue),
        FieldValue.ValueTypeOneofCase.FloatValue => new NplnValue.Float(value.FloatValue),
        FieldValue.ValueTypeOneofCase.DoubleValue => new NplnValue.Double(value.DoubleValue),
        FieldValue.ValueTypeOneofCase.TimestampValue => new NplnValue.Moment(value.TimestampValue.ToDateTimeOffset()),
        FieldValue.ValueTypeOneofCase.StringValue => new NplnValue.Text(value.StringValue),
        FieldValue.ValueTypeOneofCase.BytesValue => new NplnValue.Bytes(value.BytesValue.ToArray()),
        FieldValue.ValueTypeOneofCase.ArrayValue => new NplnValue.Array(value.ArrayValue.Values.Select(Read).ToArray()),
        FieldValue.ValueTypeOneofCase.MapValue => ReadMap(value.MapValue),
        FieldValue.ValueTypeOneofCase.ReferenceValue => new NplnValue.Reference(value.ReferenceValue),
        _ => NplnContentValues.Null,
    };

    public static FieldValue Write(NplnValue value) => value switch
    {
        NplnValue.Null => new FieldValue { NullValue = NullKind.NullValue },
        NplnValue.Flag flag => new FieldValue { BooleanValue = flag.Content },
        NplnValue.Integer integer => new FieldValue { IntegerValue = integer.Content },
        NplnValue.Float single => new FieldValue { FloatValue = single.Content },
        NplnValue.Double wide => new FieldValue { DoubleValue = wide.Content },
        NplnValue.Moment moment => new FieldValue { TimestampValue = Timestamp.FromDateTimeOffset(moment.Content) },
        NplnValue.Text text => new FieldValue { StringValue = text.Content },
        NplnValue.Bytes bytes => new FieldValue { BytesValue = ByteString.CopyFrom(bytes.Content.Span) },
        NplnValue.Array array => new FieldValue { ArrayValue = new ArrayValue { Values = { array.Items.Select(Write) } } },
        NplnValue.Map map => new FieldValue { MapValue = WriteMap(map) },
        NplnValue.Reference reference => new FieldValue { ReferenceValue = reference.Content },
        _ => throw new InvalidOperationException("unknown document value"),
    };

    public static NplnValue.Map ReadMap(MapValue? map) => map is null
        ? NplnContentValues.NoFields
        : new NplnValue.Map(map.Fields.ToDictionary(pair => pair.Key, pair => Read(pair.Value), StringComparer.Ordinal));

    public static MapValue WriteMap(NplnValue.Map map)
    {
        var result = new MapValue();
        foreach (var (key, value) in map.Fields)
        {
            result.Fields[key] = Write(value);
        }

        return result;
    }
}
