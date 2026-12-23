using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.toyohr.v1.CoopScenario: короткие коды сценариев Salmon Run. Код выводится из пути
/// документа, поэтому регистрация одного документа повторяет тот же код.
/// </summary>
public sealed class CoopScenarioService(NplnTenant tenant, INplnDocumentStore documents, INplnUgcStore ugc, NplnShortCodes codes, ILogger<CoopScenarioService> logger)
    : CoopScenario.CoopScenarioBase
{
    public override Task<CoopScenarioRegisterDocumentResponse> RegisterDocument(CoopScenarioRegisterDocumentRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var path = NplnContentNames.DocumentPath(request.Name, tenant);
            if (await documents.FindAsync(NplnDocumentArea.Player, path, context.CancellationToken).ConfigureAwait(false) is null)
            {
                throw NplnContentException.NotFound("Document", request.Name);
            }

            var code = codes.Scenario(path);
            if (await ugc.FindScenarioAsync(code, context.CancellationToken).ConfigureAwait(false) != path)
            {
                await ugc.SaveScenarioAsync(code, path, context.CancellationToken).ConfigureAwait(false);
            }

            logger.LogInformation("CoopScenario RegisterDocument: код выдан");
            return new CoopScenarioRegisterDocumentResponse { Code = new CoopScenarioCode { Name = NplnContentNames.CoopScenarioCode(tenant.ResourceName, code) } };
        });
    }

    public override Task<ResolveCoopScenarioCodeResponse> ResolveCoopScenarioCode(ResolveCoopScenarioCodeRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var code = NplnShortCodes.Normalize(request.Name);
            if (code.Length == 0)
            {
                throw NplnContentException.InvalidArgument("missing scenario code");
            }

            var path = await ugc.FindScenarioAsync(code, context.CancellationToken).ConfigureAwait(false)
                ?? throw NplnContentException.NotFound("CoopScenarioCode", request.Name);
            var document = await documents.FindAsync(NplnDocumentArea.Player, path, context.CancellationToken).ConfigureAwait(false)
                ?? throw NplnContentException.NotFound("Document", path);
            logger.LogInformation("CoopScenario ResolveCoopScenarioCode: документ найден");
            return new ResolveCoopScenarioCodeResponse { Document = NplnDocumentCodec.Write(document, NplnContentNames.Document(tenant.ResourceName, path)) };
        });
    }
}
