using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.toyohr.v1.Replay: коды повторов битвы. Код начинается с R и вводится игроком
/// с дефисами, поэтому перед поиском дефисы снимаются, а буквы приводятся к верхнему регистру.
/// </summary>
public sealed class ReplayService(NplnTenant tenant, INplnDocumentStore documents, INplnUgcStore ugc, NplnShortCodes codes, TimeProvider clock, ILogger<ReplayService> logger)
    : Replay.ReplayBase
{
    public override Task<ReplayRegisterDocumentResponse> RegisterDocument(ReplayRegisterDocumentRequest request, ServerCallContext context)
    {
        var caller = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var path = NplnContentNames.DocumentPath(request.Name, tenant);
            // Повтор регистрирует только владелец документа.
            if (!NplnDocumentAccess.Owns(caller, path, await documents.EntryAsync(path, context.CancellationToken).ConfigureAwait(false)))
            {
                throw NplnContentException.PermissionDenied("not your replay document");
            }

            if (await documents.FindAsync(NplnDocumentArea.Player, path, context.CancellationToken).ConfigureAwait(false) is null)
            {
                throw NplnContentException.NotFound("Document", request.Name);
            }

            var code = await ugc.ReplayOrAddAsync(new NplnReplayCode(codes.Replay(path), path, caller, clock.GetUtcNow()), context.CancellationToken).ConfigureAwait(false);
            logger.LogInformation("Replay RegisterDocument: код выдан");
            return new ReplayRegisterDocumentResponse
            {
                Code = new ReplayCode
                {
                    Name = NplnContentNames.ReplayCode(tenant.ResourceName, code.Code),
                    Document = NplnContentNames.Document(tenant.ResourceName, path),
                    Timestamp = NplnDocumentCodec.Stamp(code.Created),
                },
            };
        });
    }

    public override Task<ResolveReplayCodeResponse> ResolveReplayCode(ResolveReplayCodeRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var typed = NplnShortCodes.NormalizeReplay(request.Name);
            if (typed.Length == 0)
            {
                throw NplnContentException.InvalidArgument("missing replay code");
            }

            var code = await ugc.FindReplayAsync(typed, context.CancellationToken).ConfigureAwait(false)
                ?? throw NplnContentException.NotFound("ReplayCode", request.Name);
            var document = await documents.FindAsync(NplnDocumentArea.Player, code.Path, context.CancellationToken).ConfigureAwait(false)
                ?? throw NplnContentException.NotFound("Document", code.Path);
            logger.LogInformation("Replay ResolveReplayCode: документ найден");
            return new ResolveReplayCodeResponse { Document = NplnDocumentCodec.Write(document, NplnContentNames.Document(tenant.ResourceName, code.Path)) };
        });
    }

    /// <summary>
    /// Зарезервированные игроку повторы выдаются один раз и снимаются. В протоколе нет вызова, который
    /// создаёт бронирования (в эталоне список тоже всегда пуст), поэтому ответ всегда пустой, но
    /// корректной формы: игра не остаётся ждать списка.
    /// </summary>
    public override Task<FulfillReservationsResponse> FulfillReservations(FulfillReservationsRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() =>
        {
            logger.LogInformation("Replay FulfillReservations: бронирований нет");
            return Task.FromResult(new FulfillReservationsResponse { Timestamp = NplnDocumentCodec.Stamp(clock.GetUtcNow()) });
        });
    }
}
