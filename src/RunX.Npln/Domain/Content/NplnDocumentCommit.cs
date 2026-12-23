using RunX.Npln.Ports.Content;

namespace RunX.Npln.Domain.Content;

/// <summary>
/// Проверка и применение фиксации документов: право записи, условия, маски полей, преобразования,
/// вложения и пределы. Читает состояние хранилища, ничего в нём не меняя, и возвращает готовый план:
/// хранилище применяет план одним шагом, поэтому фиксация вся либо проходит, либо отклоняется.
/// </summary>
public static class NplnDocumentCommit
{
    public static NplnCommitPlan Plan(INplnDocumentState state, string caller, IReadOnlyList<NplnDocumentWrite> writes, DateTimeOffset now)
    {
        if (writes.Count > NplnContentLimits.OperationsPerCommit)
        {
            throw NplnContentException.InvalidArgument("too many write operations");
        }

        var staged = new Dictionary<string, NplnDocumentEntry>(StringComparer.Ordinal);
        NplnDocumentEntry Current(string path) => staged.TryGetValue(path, out var entry) ? entry : state.Find(path);

        var outcomes = new List<NplnCommitPlan.Write>(writes.Count);
        for (var index = 0; index < writes.Count; index++)
        {
            try
            {
                outcomes.Add(Apply(writes[index], Current, caller, now, staged));
            }
            catch (NplnContentException exception)
            {
                exception.OperationIndex = index + 1;
                exception.OperationKind = Kind(writes[index]);
                throw;
            }
        }

        CheckCapacity(state, staged, caller);
        return new NplnCommitPlan(now, outcomes, staged);
    }

    private static string Kind(NplnDocumentWrite write) => write switch
    {
        NplnDocumentWrite.Update => "update",
        NplnDocumentWrite.Delete => "delete",
        NplnDocumentWrite.Transform => "transform",
        NplnDocumentWrite.PutAttachment => "put-attachment",
        NplnDocumentWrite.DropAttachment => "drop-attachment",
        _ => "import-attachment",
    };

    private static NplnCommitPlan.Write Apply(NplnDocumentWrite write, Func<string, NplnDocumentEntry> current, string caller, DateTimeOffset now, Dictionary<string, NplnDocumentEntry> staged) => write switch
    {
        NplnDocumentWrite.Update update => Update(update, current(update.Path), caller, now, staged),
        NplnDocumentWrite.Delete delete => Delete(delete, current(delete.Path), caller, now, staged),
        NplnDocumentWrite.Transform transform => Transform(transform, current(transform.Path), caller, now, staged),
        NplnDocumentWrite.PutAttachment put => PutAttachment(put, current(put.Path), caller, now, staged),
        NplnDocumentWrite.DropAttachment drop => DropAttachment(drop, current(drop.Path), caller, now, staged),
        _ => ImportAttachment((NplnDocumentWrite.ImportAttachment)write, current(((NplnDocumentWrite.ImportAttachment)write).Path), caller),
    };

    private static NplnCommitPlan.Write Update(NplnDocumentWrite.Update write, NplnDocumentEntry entry, string caller, DateTimeOffset now, Dictionary<string, NplnDocumentEntry> staged)
    {
        if (!NplnDocumentAccess.Owns(caller, write.Path, entry))
        {
            throw NplnContentException.PermissionDenied("not your document");
        }

        Check(write.Condition, entry.Document);
        var fields = write.Mask.Count == 0 ? write.Fields : Masked(entry.Document?.Fields ?? NplnContentValues.NoFields, write.Fields, write.Mask);
        if (NplnValueSize.Of(fields) > NplnContentLimits.DocumentBytes)
        {
            throw NplnContentException.InvalidArgument("document too large");
        }

        staged[write.Path] = NplnDocumentAccess.Claim(caller, write.Path, entry with { Document = Stored(write.Path, entry, fields, now) });
        return new NplnCommitPlan.Write(now, []);
    }

    /// <summary>Документ после записи: у существующего сохраняется время создания, новое создаётся сейчас.</summary>
    private static NplnStoredDocument Stored(string path, NplnDocumentEntry entry, NplnValue.Map fields, DateTimeOffset now) =>
        entry.Document is null ? new NplnStoredDocument(path, fields, now, now) : entry.Document with { Fields = fields, Updated = now };

    private static NplnValue.Map Masked(NplnValue.Map stored, NplnValue.Map sent, IReadOnlyList<string> mask)
    {
        var fields = stored;
        foreach (var path in mask)
        {
            fields = NplnFieldPaths.Set(fields, path, NplnFieldPaths.Find(sent, path));
        }

        return fields;
    }

    private static NplnCommitPlan.Write Delete(NplnDocumentWrite.Delete write, NplnDocumentEntry entry, string caller, DateTimeOffset now, Dictionary<string, NplnDocumentEntry> staged)
    {
        if (!NplnDocumentAccess.Owns(caller, write.Path, entry))
        {
            throw NplnContentException.PermissionDenied("not your document");
        }

        Check(write.Condition, entry.Document);
        staged[write.Path] = NplnDocumentEntry.Absent;
        return new NplnCommitPlan.Write(now, []);
    }

    private static void Check(NplnWriteCondition? condition, NplnStoredDocument? document)
    {
        if (condition is null)
        {
            return;
        }

        if (condition.Exists is bool exists)
        {
            if (exists && document is null)
            {
                // Игра перечитывает документ после NotFound и повторяет запись с условием «существует».
                throw NplnContentException.NotFound("Document", "precondition");
            }

            if (!exists && document is not null)
            {
                throw NplnContentException.AlreadyExists("document already exists");
            }
        }

        if (condition.UpdatedAt is { } expected && (document is null || document.Updated.UtcDateTime != expected.UtcDateTime))
        {
            throw NplnContentException.FailedPrecondition("document changed");
        }
    }

    private static NplnCommitPlan.Write Transform(NplnDocumentWrite.Transform write, NplnDocumentEntry entry, string caller, DateTimeOffset now, Dictionary<string, NplnDocumentEntry> staged)
    {
        if (!NplnDocumentAccess.Owns(caller, write.Path, entry))
        {
            throw NplnContentException.PermissionDenied("not your document");
        }

        var fields = entry.Document?.Fields ?? NplnContentValues.NoFields;
        var results = new List<NplnValue>(write.Changes.Count);
        foreach (var change in write.Changes)
        {
            var result = Change(NplnFieldPaths.Find(fields, change.Path), change, now);
            if (result is null)
            {
                continue;
            }

            results.Add(result);
            fields = NplnFieldPaths.Put(fields, change.Path, result);
        }

        staged[write.Path] = NplnDocumentAccess.Claim(caller, write.Path, entry with { Document = Stored(write.Path, entry, fields, now) });
        return new NplnCommitPlan.Write(now, results);
    }

    /// <summary>Новое значение поля после преобразования. null, если преобразование пустое.</summary>
    private static NplnValue? Change(NplnValue? current, NplnFieldChange change, DateTimeOffset now) => change.Transform switch
    {
        NplnFieldChange.Kind.RequestTime => new NplnValue.Moment(now),
        NplnFieldChange.Kind.Increment when (current is null or NplnValue.Integer) && change.Operand is NplnValue.Integer =>
            new NplnValue.Integer(current.AsInteger() + change.Operand.AsInteger()),
        NplnFieldChange.Kind.Increment => new NplnValue.Double(NplnValueOrder.Numeric(current) + NplnValueOrder.Numeric(change.Operand)),
        NplnFieldChange.Kind.Maximum when NplnValueOrder.IsNumber(current) => AtLeast(current, change.Operand) ? current : change.Operand,
        NplnFieldChange.Kind.Minimum when NplnValueOrder.IsNumber(current) => AtLeast(change.Operand, current) ? current : change.Operand,
        NplnFieldChange.Kind.Maximum or NplnFieldChange.Kind.Minimum => change.Operand,
        _ => null,
    };

    /// <summary>Число слева не меньше числа справа. Целые сравниваются точно, NaN меньше любого числа.</summary>
    private static bool AtLeast(NplnValue? left, NplnValue? right) => left is NplnValue.Integer integer && right is NplnValue.Integer otherInteger
        ? integer.Content >= otherInteger.Content
        : NplnValueOrder.Numeric(left) >= NplnValueOrder.Numeric(right);

    private static NplnCommitPlan.Write PutAttachment(NplnDocumentWrite.PutAttachment write, NplnDocumentEntry entry, string caller, DateTimeOffset now, Dictionary<string, NplnDocumentEntry> staged)
    {
        if (!NplnDocumentAccess.OwnsAttachment(caller, write.Path, entry, mayClaim: false))
        {
            throw NplnContentException.PermissionDenied("not your attachment");
        }

        if (write.MustExist is bool mustExist && mustExist != (entry.Attachment is not null))
        {
            throw NplnContentException.FailedPrecondition("attachment existence");
        }

        if (write.Body.Length is 0 or > NplnContentLimits.DocumentBytes)
        {
            throw NplnContentException.InvalidArgument("attachment size");
        }

        staged[write.Path] = entry with { Attachment = new NplnAttachment(write.Body, write.MimeType) };
        return new NplnCommitPlan.Write(now, []);
    }

    private static NplnCommitPlan.Write DropAttachment(NplnDocumentWrite.DropAttachment write, NplnDocumentEntry entry, string caller, DateTimeOffset now, Dictionary<string, NplnDocumentEntry> staged)
    {
        if (!NplnDocumentAccess.OwnsAttachment(caller, write.Path, entry, mayClaim: false))
        {
            throw NplnContentException.PermissionDenied("not your attachment");
        }

        if (entry.Attachment is not null)
        {
            staged[write.Path] = entry with { Attachment = null };
        }

        return new NplnCommitPlan.Write(now, []);
    }

    private static NplnCommitPlan.Write ImportAttachment(NplnDocumentWrite.ImportAttachment write, NplnDocumentEntry entry, string caller)
    {
        if (!NplnDocumentAccess.OwnsAttachment(caller, write.Path, entry, mayClaim: true))
        {
            throw NplnContentException.PermissionDenied("not your attachment");
        }

        // Адреса загрузки этот сервер не выдаёт, поэтому подтверждённой загрузки с присланным адресом нет.
        throw NplnContentException.PermissionDenied("invalid upload");
    }

    private static void CheckCapacity(INplnDocumentState state, IReadOnlyDictionary<string, NplnDocumentEntry> staged, string caller)
    {
        long totalBytes = state.AttachmentBytesTotal;
        long ownBytes = state.AttachmentBytesOf(caller);
        var documents = state.Count;
        foreach (var (path, entry) in staged)
        {
            var before = state.Find(path);
            var delta = entry.AttachmentSize - before.AttachmentSize;
            totalBytes += delta;
            if (NplnDocumentAccess.UserOf(path) == caller || before.Owner == caller || entry.Owner == caller)
            {
                ownBytes += delta;
            }

            if (before.Document is null && entry.Document is not null)
            {
                documents++;
            }
            else if (before.Document is not null && entry.Document is null)
            {
                documents--;
            }
        }

        if (documents > NplnContentLimits.DocumentsTotal)
        {
            throw NplnContentException.ResourceExhausted("store full");
        }

        if (totalBytes > NplnContentLimits.AttachmentBytesTotal || ownBytes > NplnContentLimits.AttachmentBytesPerPlayer)
        {
            throw NplnContentException.ResourceExhausted("attachment quota");
        }
    }
}
