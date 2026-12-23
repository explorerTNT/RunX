using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>Перевод документов и времени между протоколом ugcstore и доменом.</summary>
public static class NplnDocumentCodec
{
    /// <summary>Документ для ответа: имя под настоящим тенантом, поля и оба времени.</summary>
    public static Document Write(NplnStoredDocument document, string name) => new()
    {
        Name = name,
        Fields = NplnValueCodec.WriteMap(document.Fields),
        CreateTime = Stamp(document.Created),
        UpdateTime = Stamp(document.Updated),
    };

    public static Timestamp Stamp(DateTimeOffset moment) => Timestamp.FromDateTimeOffset(moment);

    public static DateTimeOffset? Moment(Timestamp? stamp) => stamp is null ? null : stamp.ToDateTimeOffset();
}
