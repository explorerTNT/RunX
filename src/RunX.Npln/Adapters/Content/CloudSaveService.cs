using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.toyohr.v1.CloudSave: облачное сохранение игрока, одна запись на игрока. Запись лежит
/// во внутренней области хранилища, у которой нет адреса, собираемого из имени документа, поэтому
/// через ugcstore её не прочесть и не изменить.
/// </summary>
public sealed class CloudSaveService(
    NplnTenant tenant,
    NplnOptions options,
    INplnDocumentStore store,
    NplnShortCodes codes,
    ILogger<CloudSaveService> logger) : CloudSave.CloudSaveBase
{
    public override Task<SaveRecord> CreateSaveRecord(CreateSaveRecordRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var sent = NplnValueCodec.ReadMap(request.SaveRecord?.SaveData);
            var record = await store.ModifyAsync(NplnDocumentArea.Save, user, (current, now) =>
            {
                if (current is not null)
                {
                    throw NplnContentException.AlreadyExists("save record already exists");
                }

                return Compose(user, null, NplnSaveMerge.Merge(NplnContentValues.NoFields, sent), now);
            }, context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation("CloudSave CreateSaveRecord: полей {Count}", record!.Fields.Fields.Count);
            return Write(record!, user);
        });
    }

    public override Task<SaveRecord> GetSaveRecord(GetSaveRecordRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            // Игрок без записи получает NotFound после заголовков (их уже отправил перехватчик)
            // и уходит на экраны первого запуска.
            var record = await store.ModifyAsync(NplnDocumentArea.Save, user, (current, now) =>
            {
                if (current is null)
                {
                    return null;
                }

                var fields = Progress(current.Fields, user);
                return ReferenceEquals(fields, current.Fields) ? null : current with { Fields = fields, Updated = Later(current.Updated, now) };
            }, context.CancellationToken).ConfigureAwait(false) ?? throw NplnContentException.NotFound("SaveRecord", request.Name);
            logger.LogInformation("CloudSave GetSaveRecord: полей {Count}", record.Fields.Fields.Count);
            return Write(record, user);
        });
    }

    public override Task<ValidateSaveRecordResponse> ValidateSaveRecord(ValidateSaveRecordRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return Task.FromResult(new ValidateSaveRecordResponse());
    }

    public override Task<WriteSaveRecordResponse> WriteSaveRecord(WriteSaveRecordRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var patch = NplnValueCodec.ReadMap(request.SaveRecord?.SaveData);
            var stale = false;
            var record = await store.ModifyAsync(NplnDocumentArea.Save, user, (current, now) =>
            {
                if (current is null)
                {
                    throw NplnContentException.NotFound("SaveRecord", request.Name);
                }

                // Устаревшее update_time не отвергается: ответ настоящего сервера на него не измерен,
                // а отказ вслепую мог бы отнять у игрока прогресс. Расхождение только отмечается.
                stale |= NplnDocumentCodec.Moment(request.UpdateTime) is { } sent && sent.UtcDateTime != current.Updated.UtcDateTime;
                return Compose(user, current, NplnSaveMerge.Merge(current.Fields, patch), now);
            }, context.CancellationToken).ConfigureAwait(false);
            if (stale)
            {
                logger.LogWarning("CloudSave WriteSaveRecord: update_time не совпал с хранимым, запись применена");
            }

            logger.LogInformation(
                "CloudSave WriteSaveRecord: вид {Kind}, изменено полей {Count}",
                NplnLogLabels.Kind(NplnContentNames.LastSegment(request.SaveEventType)),
                patch.Fields.Count);
            return new WriteSaveRecordResponse { Timestamp = NplnDocumentCodec.Stamp(record!.Updated) };
        });
    }

    public override Task<ChangeUserNameResponse> ChangeUserName(ChangeUserNameRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var record = await store.ModifyAsync(NplnDocumentArea.Save, user, (current, now) =>
            {
                if (current is null)
                {
                    throw NplnContentException.NotFound("SaveRecord", request.SaveRecord);
                }

                return current with { Fields = Progress(current.Fields, user).With("UserName", NplnContentValues.Text(request.UserName)), Updated = Later(current.Updated, now) };
            }, context.CancellationToken).ConfigureAwait(false) ?? throw NplnContentException.NotFound("SaveRecord", request.SaveRecord);
            logger.LogInformation("CloudSave ChangeUserName: имя изменено");
            // Четырёхзначный идентификатор игрока присваивает сервер и возвращает при смене имени.
            var identifier = record.Fields.Get("Identifier").AsText();
            return new ChangeUserNameResponse
            {
                Identifier = identifier.Length == 0 ? codes.NameTag(user) : identifier,
                Timestamp1 = NplnDocumentCodec.Stamp(record.Updated),
                Timestamp2 = NplnDocumentCodec.Stamp(record.Updated),
            };
        });
    }

    public override Task<DeleteSaveRecordResponse> DeleteSaveRecord(DeleteSaveRecordRequest request, ServerCallContext context)
    {
        var user = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            await store.RemoveAsync(NplnDocumentArea.Save, user, context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation("CloudSave DeleteSaveRecord: запись удалена");
            return new DeleteSaveRecordResponse();
        });
    }

    /// <summary>Поля сохранения с идентификатором игрока и настройками стартового прогресса.</summary>
    private NplnValue.Map Progress(NplnValue.Map fields, string user) =>
        NplnSaveProgress.Apply(fields, options.UnlockPrivateBattle, options.StarterLevel, codes.NameTag(user));

    /// <summary>Запись после изменения: время изменения строго растёт, игра присылает его обратно со следующей записью.</summary>
    private NplnStoredDocument Compose(string user, NplnStoredDocument? current, NplnValue.Map fields, DateTimeOffset now)
    {
        var progress = Progress(fields, user);
        if (NplnValueSize.Of(progress) > NplnContentLimits.SaveRecordBytes)
        {
            throw NplnContentException.ResourceExhausted("save record too large");
        }

        return new NplnStoredDocument(user, progress, current?.Created ?? now, current is null ? now : Later(current.Updated, now));
    }

    private static DateTimeOffset Later(DateTimeOffset updated, DateTimeOffset now) => now > updated ? now : updated.AddMilliseconds(1);

    private SaveRecord Write(NplnStoredDocument record, string user) => new()
    {
        Name = NplnContentNames.SaveRecord(tenant.ResourceName, user),
        SaveData = NplnValueCodec.WriteMap(record.Fields),
        CreateTime = NplnDocumentCodec.Stamp(record.Created),
        UpdateTime = NplnDocumentCodec.Stamp(record.Updated),
    };
}
