using Microsoft.Extensions.Logging;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>Фиксация документов игрока: операции запроса превращаются в записи домена и применяются хранилищем целиком.</summary>
public sealed class UgcDocumentCommitter(NplnTenant tenant, INplnDocumentStore store, ILogger<UgcDocumentCommitter> logger)
{
    public async Task<CommitDocumentsResponse> CommitAsync(CommitDocumentsRequest request, string caller, CancellationToken cancellationToken)
    {
        NplnCommitPlan plan;
        try
        {
            var writes = request.WriteOperations.Select(operation => NplnWriteCodec.Read(operation, tenant)).ToArray();
            plan = await store.CommitAsync(caller, writes, cancellationToken).ConfigureAwait(false);
        }
        catch (NplnContentException exception)
        {
            // В журнал попадает только номер и вид операции и причина: ни имён игроков, ни содержимого.
            logger.LogWarning(
                "Ugcstore CommitDocuments: отказ {Reason}, операция {Index} из {Total}, вид {Kind}",
                exception.Reason,
                exception.OperationIndex,
                request.WriteOperations.Count,
                exception.OperationKind.Length == 0 ? "request" : exception.OperationKind);
            throw;
        }

        logger.LogInformation("Ugcstore CommitDocuments: применено операций {Count}", plan.Outcomes.Count);
        var response = new CommitDocumentsResponse { CommitTime = NplnDocumentCodec.Stamp(plan.Committed) };
        foreach (var outcome in plan.Outcomes)
        {
            var result = new WriteResult { UpdateTime = NplnDocumentCodec.Stamp(outcome.Updated) };
            result.TransformResults.AddRange(outcome.TransformResults.Select(NplnValueCodec.Write));
            response.WriteResults.Add(result);
        }

        return response;
    }
}
