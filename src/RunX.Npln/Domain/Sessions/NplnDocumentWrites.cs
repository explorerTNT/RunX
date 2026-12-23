using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Запись документов в службе сессий. Пишет только подключённый участник комнаты; чужой документ
/// станции и чужой отчёт судьи трогать нельзя, вердикт судьи принадлежит серверу. Набор операций
/// проверяется целиком до применения, чтобы отказ не оставлял частичной записи.
/// </summary>
public static class NplnDocumentWrites
{
    public static List<WriteResult> Apply(NplnSessionState state, NplnRoom room, string writer, IReadOnlyList<WriteOperation> operations)
    {
        var connection = room.Connections.GetValueOrDefault(writer)
            ?? throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "caller is not an active member of the game session", "GameSession", room.Id);
        var isHost = room.WriterHost == connection.UserName;
        foreach (var operation in operations)
        {
            Check(connection, isHost, operation);
        }

        var results = new List<WriteResult>(operations.Count);
        foreach (var operation in operations)
        {
            results.Add(ApplyOne(state, room, isHost, operation));
        }

        return results;
    }

    /// <summary>Документ операции записи или удаления.</summary>
    public static string NameOf(WriteOperation operation) => operation.OperationTypeCase switch
    {
        WriteOperation.OperationTypeOneofCase.UpdateDocument => operation.UpdateDocument.Document.Name,
        WriteOperation.OperationTypeOneofCase.MergeDocument => operation.MergeDocument.Document.Name,
        WriteOperation.OperationTypeOneofCase.TransformDocument => operation.TransformDocument.Name,
        WriteOperation.OperationTypeOneofCase.DeleteDocument => operation.DeleteDocument.Name,
        _ => string.Empty,
    };

    /// <summary>Документ в том виде, в каком он уходит другим консолям: с серверными полями станции и комнаты.</summary>
    public static MapValue Present(NplnSessionState state, NplnRoom room, string name, MapValue stored)
    {
        if (NplnDocumentNames.IsStation(name))
        {
            return NplnDocumentFields.OverlayStation(room, NplnDocumentNames.SessionIdIn(name), stored);
        }

        return NplnDocumentNames.IsRoom(name)
            ? NplnDocumentFields.RoomSettings(room, NplnDocumentNames.RoomPart(name), stored, state.Now) ?? stored
            : stored;
    }

    private static void Check(NplnRoomConnection writer, bool isHost, WriteOperation operation)
    {
        var name = NameOf(operation);
        if (name.Length == 0)
        {
            throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "a write operation names no document");
        }

        if (NplnDocumentNames.StationOwner(name) is { } owner && owner != writer.UserSessionId && !isHost)
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "cannot modify another member's station document");
        }

        if (NplnDocumentNames.IsVerdict(name))
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "the referee verdict is owned by the server");
        }

        if (NplnDocumentNames.ReportOwner(name) is { } slot && slot != writer.UserSessionId && slot != writer.UserName)
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "cannot modify another member's referee document");
        }
    }

    private static WriteResult ApplyOne(NplnSessionState state, NplnRoom room, bool isHost, WriteOperation operation)
    {
        var name = NameOf(operation);
        switch (operation.OperationTypeCase)
        {
            case WriteOperation.OperationTypeOneofCase.UpdateDocument:
            case WriteOperation.OperationTypeOneofCase.MergeDocument:
                var document = operation.UpdateDocument?.Document ?? operation.MergeDocument!.Document;
                var merged = Merge(room.Documents.GetValueOrDefault(name), document.Fields);
                room.Documents[name] = merged;
                Publish(state, room, isHost, name, merged);
                return new WriteResult { UpdateResult = new UpdateResult() };
            case WriteOperation.OperationTypeOneofCase.TransformDocument:
                // Преобразование применяется к текущему значению поля, и его результат возвращается игре.
                var transformed = new List<Value>();
                var fields = NplnValues.Copy(room.Documents.GetValueOrDefault(name));
                foreach (var transform in operation.TransformDocument.FieldTransforms)
                {
                    // Игра заключает путь поля в обратные кавычки.
                    var path = transform.FieldPath.Trim('`');
                    var value = Transformed(transform, NplnValues.At(fields, path), state.Now);
                    fields.Fields[path] = value;
                    transformed.Add(value);
                }

                room.Documents[name] = fields;
                Publish(state, room, isHost, name, fields);
                return new WriteResult { TransformResult = new TransformResult { Results = { transformed } } };
            case WriteOperation.OperationTypeOneofCase.DeleteDocument:
                room.Documents.Remove(name);
                state.Emit(NplnSessionEvent.Document(room.Id, name, DocumentChange.Types.DocumentChangeType.Deleted, null));
                return new WriteResult { DeleteResult = new DeleteResult() };
            default:
                return new WriteResult();
        }
    }

    private static void Publish(NplnSessionState state, NplnRoom room, bool isHost, string name, MapValue stored)
    {
        state.Emit(NplnSessionEvent.Document(room.Id, name, DocumentChange.Types.DocumentChangeType.Updated, Present(state, room, name, stored)));
        if (isHost && Mirror(room, stored))
        {
            state.Emit(NplnSessionEvent.Wake(room.Id));
        }

        NplnReferee.OnWritten(state, room, name, stored);
    }

    /// <summary>Карта свойств комнаты объединяется рекурсивно: последовательные частичные записи сохраняют прежние ключи.</summary>
    private static MapValue Merge(MapValue? basis, MapValue? overlay)
    {
        var merged = NplnValues.Merge(basis, overlay);
        if (NplnValues.MapOf(basis, "prp") is { } current && NplnValues.MapOf(overlay, "prp") is { } partial)
        {
            merged.Fields["prp"] = NplnValues.Map(NplnValues.Merge(current, partial).Fields);
        }

        return merged;
    }

    /// <summary>
    /// Запись хоста про свойства и видимость комнаты попадает и в саму комнату: так поиск и документы
    /// видят обновлённый блоб, пароль и признаки доступа. Присоединившийся так менять комнату не может.
    /// </summary>
    private static bool Mirror(NplnRoom room, MapValue stored)
    {
        var fields = NplnValues.MapOf(stored, "rs") is { } nested
            && !stored.Fields.ContainsKey("prp")
            && !stored.Fields.ContainsKey("ip")
            && !stored.Fields.ContainsKey("cp")
            && !stored.Fields.ContainsKey("pw")
            ? new MapValue { Fields = { nested.Fields } }
            : stored;
        var mirrored = false;
        if (NplnValues.MapOf(fields, "prp") is { } properties)
        {
            room.Properties = NplnValues.Merge(room.Properties, properties);
            mirrored = true;
        }

        if (NplnValues.At(fields, "ip") is { ValueTypeCase: Value.ValueTypeOneofCase.BooleanValue } visible)
        {
            room.IsPublic = visible.BooleanValue;
            mirrored = true;
        }

        if (NplnValues.At(fields, "cp") is { ValueTypeCase: Value.ValueTypeOneofCase.BooleanValue } open)
        {
            room.CanParticipate = open.BooleanValue;
            mirrored = true;
        }

        if (NplnValues.At(fields, "pw") is { ValueTypeCase: Value.ValueTypeOneofCase.StringValue } password)
        {
            room.Password = password.StringValue;
            mirrored = true;
        }

        return mirrored;
    }

    private static Value Transformed(FieldTransform transform, Value? current, DateTimeOffset now)
    {
        switch (transform.TransformTypeCase)
        {
            case FieldTransform.TransformTypeOneofCase.SetServerValue:
                return NplnValues.Moment(now);
            case FieldTransform.TransformTypeOneofCase.Increment:
                return transform.Increment.ValueTypeCase == Value.ValueTypeOneofCase.DoubleValue
                    || current?.ValueTypeCase == Value.ValueTypeOneofCase.DoubleValue
                    ? new Value { DoubleValue = NumberOf(current) + NumberOf(transform.Increment) }
                    : new Value { IntegerValue = LongOf(current) + LongOf(transform.Increment) };
            case FieldTransform.TransformTypeOneofCase.Maximum:
                return NumberOf(current) >= NumberOf(transform.Maximum) ? current ?? transform.Maximum : transform.Maximum;
            case FieldTransform.TransformTypeOneofCase.Minimum:
                return NumberOf(current) <= NumberOf(transform.Minimum) ? current ?? transform.Minimum : transform.Minimum;
            default:
                return current ?? NplnValues.EmptyMap();
        }
    }

    /// <summary>Целое значение поля; вещественное округляется к целому, иначе ноль.</summary>
    private static long LongOf(Value? value) => value?.ValueTypeCase == Value.ValueTypeOneofCase.IntegerValue
        ? value.IntegerValue
        : (long)NumberOf(value);

    /// <summary>Числовое значение поля: целое или вещественное, иначе ноль.</summary>
    private static double NumberOf(Value? value) => value?.ValueTypeCase switch
    {
        Value.ValueTypeOneofCase.IntegerValue => value.IntegerValue,
        Value.ValueTypeOneofCase.DoubleValue => value.DoubleValue,
        _ => 0,
    };
}
