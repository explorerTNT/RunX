using Grpc.Core;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>Чтение документов игрока: один документ, набор по именам и структурированный запрос.</summary>
public sealed class UgcDocumentReader(NplnTenant tenant, INplnDocumentStore store, TimeProvider clock)
{
    /// <summary>Отсутствующий документ отвечает NotFound: пустой ответ игра разбирает как документ с пустым именем и падает.</summary>
    public async Task<Document> ReadAsync(GetDocumentRequest request, CancellationToken cancellationToken)
    {
        var path = NplnContentNames.DocumentPath(request.Name, tenant);
        var document = await store.FindAsync(NplnDocumentArea.Player, path, cancellationToken).ConfigureAwait(false)
            ?? throw NplnContentException.NotFound("Document", path);
        return NplnDocumentCodec.Write(NplnFieldPaths.Masked(document, request.ReadMask?.Paths), NplnContentNames.Document(tenant.ResourceName, path));
    }

    /// <summary>По одному ответу на каждое имя, в порядке запроса: найденный документ или имя отсутствующего.</summary>
    public async Task ReadManyAsync(BulkGetDocumentsRequest request, IServerStreamWriter<BulkGetDocumentsResponse> stream, CancellationToken cancellationToken)
    {
        var readTime = NplnDocumentCodec.Stamp(clock.GetUtcNow());
        foreach (var name in request.Names)
        {
            var response = new BulkGetDocumentsResponse { ReadTime = readTime, Missing = name };
            var path = NplnContentNames.DocumentPath(name, tenant);
            var document = await store.FindAsync(NplnDocumentArea.Player, path, cancellationToken).ConfigureAwait(false);
            if (document is not null)
            {
                response.Found = NplnDocumentCodec.Write(NplnFieldPaths.Masked(document, request.ReadMask?.Paths), NplnContentNames.Document(tenant.ResourceName, path));
            }

            await stream.WriteAsync(response, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Запрос. Ничего не найдено: один ответ только со временем чтения, иначе по ответу на документ,
    /// и первый несёт число пропущенных смещением.
    /// </summary>
    public async Task QueryAsync(RunQueryRequest request, IServerStreamWriter<RunQueryResponse> stream, CancellationToken cancellationToken)
    {
        var query = NplnQueryCodec.Read(request.StructuredQuery, NplnContentNames.QueryParent(request.Parent, tenant));
        var outcome = await store.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        var readTime = NplnDocumentCodec.Stamp(clock.GetUtcNow());
        if (outcome.Documents.Count == 0)
        {
            await stream.WriteAsync(new RunQueryResponse { ReadTime = readTime, SkippedResults = outcome.Skipped }, cancellationToken).ConfigureAwait(false);
            return;
        }

        for (var index = 0; index < outcome.Documents.Count; index++)
        {
            var document = outcome.Documents[index];
            var response = new RunQueryResponse
            {
                Document = NplnDocumentCodec.Write(document, NplnContentNames.Document(tenant.ResourceName, document.Path)),
                ReadTime = readTime,
                SkippedResults = index == 0 ? outcome.Skipped : 0,
            };
            await stream.WriteAsync(response, cancellationToken).ConfigureAwait(false);
        }
    }
}
