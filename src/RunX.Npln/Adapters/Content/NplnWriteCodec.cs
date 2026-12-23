using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain.Content;
using RunX.Npln.Domain;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Перевод операций фиксации ugcstore в записи домена. Здесь же разбираются имена документов:
/// неверное имя отвергается до касания хранилища, поэтому игра получает отказ, а не аварию на имени.
/// </summary>
public static class NplnWriteCodec
{
    public static NplnDocumentWrite Read(WriteOperation operation, NplnTenant tenant) => operation.OperationTypeCase switch
    {
        WriteOperation.OperationTypeOneofCase.UpdateDocument => Update(operation.UpdateDocument, tenant),
        WriteOperation.OperationTypeOneofCase.DeleteDocument => new NplnDocumentWrite.Delete(
            NplnContentNames.DocumentPath(operation.DeleteDocument.Name, tenant),
            Condition(operation.DeleteDocument.CurrentDocument)),
        WriteOperation.OperationTypeOneofCase.TransformDocument => Transform(operation.TransformDocument, tenant),
        WriteOperation.OperationTypeOneofCase.SetAttachment => PutAttachment(operation.SetAttachment, tenant),
        WriteOperation.OperationTypeOneofCase.UnsetAttachment => new NplnDocumentWrite.DropAttachment(
            NplnContentNames.DocumentPath(operation.UnsetAttachment.Parent, tenant),
            operation.UnsetAttachment.Force),
        WriteOperation.OperationTypeOneofCase.ImportAttachment => new NplnDocumentWrite.ImportAttachment(
            NplnContentNames.DocumentPath(operation.ImportAttachment.Parent, tenant),
            operation.ImportAttachment.Uri,
            operation.ImportAttachment.MimeType),
        _ => throw NplnContentException.Unimplemented("unknown write"),
    };

    private static NplnDocumentWrite Update(UpdateDocumentRequest request, NplnTenant tenant)
    {
        var document = request.Document;
        if (document is null)
        {
            throw NplnContentException.InvalidArgument("not a document name");
        }

        return new NplnDocumentWrite.Update(NplnContentNames.DocumentPath(document.Name, tenant), NplnValueCodec.ReadMap(document.Fields), Mask(document, request.UpdateMask), Condition(request.CurrentDocument));
    }

    /// <summary>
    /// Поля маски записи. Пустой список заменяет все поля: маска без путей, со звёздочкой или только
    /// с fields отбирает весь документ. Отсутствующее в присланном документе поле маски удаляется.
    /// </summary>
    private static IReadOnlyList<string> Mask(Document document, FieldMask? mask)
    {
        if (mask is null)
        {
            return [];
        }

        List<string> paths = [];
        foreach (var raw in mask.Paths)
        {
            var path = raw.Trim();
            if (path.Length == 0 || path is "*" or "fields" or "fields.*")
            {
                return [];
            }

            if (path.StartsWith("fields.", StringComparison.Ordinal))
            {
                path = path["fields.".Length..];
                if (path.Length == 0 || path == "*")
                {
                    return [];
                }
            }

            if (path is "name" or "create_time" or "update_time")
            {
                continue;
            }

            paths.Add(path);
        }

        return paths;
    }

    private static NplnDocumentWrite Transform(TransformDocumentRequest request, NplnTenant tenant)
    {
        var changes = request.FieldTransforms
            .Select(Change)
            .OfType<NplnFieldChange>()
            .ToArray();
        return new NplnDocumentWrite.Transform(NplnContentNames.DocumentPath(request.Name, tenant), changes);
    }

    /// <summary>
    /// Преобразование поля. Отложенные прибавления (buffered) пропускаются: их семантика не измерена,
    /// а Splatoon 3 их не присылает.
    /// </summary>
    private static NplnFieldChange? Change(FieldTransform transform) => transform.TransformTypeCase switch
    {
        FieldTransform.TransformTypeOneofCase.SetServerValue => new NplnFieldChange(transform.FieldPath, NplnFieldChange.Kind.RequestTime, null),
        FieldTransform.TransformTypeOneofCase.Increment => new NplnFieldChange(transform.FieldPath, NplnFieldChange.Kind.Increment, NplnValueCodec.Read(transform.Increment)),
        FieldTransform.TransformTypeOneofCase.Maximum => new NplnFieldChange(transform.FieldPath, NplnFieldChange.Kind.Maximum, NplnValueCodec.Read(transform.Maximum)),
        FieldTransform.TransformTypeOneofCase.Minimum => new NplnFieldChange(transform.FieldPath, NplnFieldChange.Kind.Minimum, NplnValueCodec.Read(transform.Minimum)),
        _ => null,
    };

    private static NplnWriteCondition? Condition(Precondition? precondition) => precondition switch
    {
        { ConditionTypeCase: Precondition.ConditionTypeOneofCase.Exists } => new NplnWriteCondition(precondition.Exists, null),
        { ConditionTypeCase: Precondition.ConditionTypeOneofCase.UpdateTime } => new NplnWriteCondition(null, precondition.UpdateTime.ToDateTimeOffset()),
        _ => null,
    };

    private static NplnDocumentWrite PutAttachment(SetAttachmentRequest request, NplnTenant tenant) => new NplnDocumentWrite.PutAttachment(
        NplnContentNames.DocumentPath(request.Parent, tenant),
        request.Body.ToArray(),
        request.MimeType,
        request.PreconditionCase == SetAttachmentRequest.PreconditionOneofCase.Exists ? request.Exists : null);
}
