using Nn.Npln.Gamesync.V1;
using Nn.Npln.Common;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Следствие операции над состоянием, которое выполняется за пределами хранилища: доставка
/// документа наблюдателям, пробуждение комнаты или передача итога матча в порт приёма результатов.
/// </summary>
public sealed record NplnSessionEvent(NplnSessionEvent.Kinds Kind, string RoomId)
{
    public enum Kinds
    {
        DocumentChanged,
        RoomChanged,
        RoomRemoved,
        MatchDecided,
    }

    public string? DocumentName { get; init; }

    public DocumentChange.Types.DocumentChangeType Change { get; init; }

    public MapValue? Fields { get; init; }

    public NplnMatchResult? Result { get; init; }

    public static NplnSessionEvent Document(string roomId, string name, DocumentChange.Types.DocumentChangeType change, MapValue? fields) =>
        new(Kinds.DocumentChanged, roomId) { DocumentName = name, Change = change, Fields = fields };

    public static NplnSessionEvent Wake(string roomId) => new(Kinds.RoomChanged, roomId);

    public static NplnSessionEvent Removed(string roomId) => new(Kinds.RoomRemoved, roomId);
}
