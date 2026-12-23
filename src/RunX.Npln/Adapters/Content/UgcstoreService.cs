using Grpc.Core;
using Nn.Npln.Ugcstore.V1;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.ugcstore.v1.Ugcstore: документы игрока (записи GameRecord и Hammer, заказы,
/// публикации площади) и вложения к ним. Каждый вызов требует входа: без токена перехватчик
/// получает отказ от NplnCalls.RequireUser.
/// </summary>
public sealed class UgcstoreService(UgcDocumentReader reader, UgcDocumentCommitter committer, UgcShortAliases aliases, UgcAttachmentLinks links) : Ugcstore.UgcstoreBase
{
    public override Task<Document> GetDocument(GetDocumentRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => reader.ReadAsync(request, context.CancellationToken));
    }

    public override Task BulkGetDocuments(BulkGetDocumentsRequest request, IServerStreamWriter<BulkGetDocumentsResponse> responseStream, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => reader.ReadManyAsync(request, responseStream, context.CancellationToken));
    }

    public override Task RunQuery(RunQueryRequest request, IServerStreamWriter<RunQueryResponse> responseStream, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => reader.QueryAsync(request, responseStream, context.CancellationToken));
    }

    public override Task<CommitDocumentsResponse> CommitDocuments(CommitDocumentsRequest request, ServerCallContext context)
    {
        var caller = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(() => committer.CommitAsync(request, caller, context.CancellationToken));
    }

    public override Task<IssueAttachmentUriResponse> IssueAttachmentUri(IssueAttachmentUriRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => links.IssueDownloadAsync(request, context.CancellationToken));
    }

    public override Task BulkIssueAttachmentUri(IAsyncStreamReader<IssueAttachmentUriRequest> requestStream, IServerStreamWriter<IssueAttachmentUriResponse> responseStream, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => links.IssueDownloadsAsync(requestStream, responseStream, context.CancellationToken));
    }

    public override Task<IssueUploadUriResponse> IssueUploadUri(IssueUploadUriRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => links.IssueUploadAsync(request));
    }

    public override Task<DocumentShortAlias> CreateDocumentShortAlias(CreateDocumentShortAliasRequest request, ServerCallContext context)
    {
        var caller = NplnCalls.RequireUser(context).UserName!;
        return NplnContentErrors.AnswerAsync(() => aliases.CreateAsync(request, caller, context.CancellationToken));
    }

    public override Task<DocumentShortAlias> GetDocumentShortAlias(GetDocumentShortAliasRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => aliases.GetAsync(request, context.CancellationToken));
    }

    public override Task<BulkGetDocumentShortAliasesResponse> BulkGetDocumentShortAliases(BulkGetDocumentShortAliasesRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return NplnContentErrors.AnswerAsync(() => aliases.GetManyAsync(request, context.CancellationToken));
    }
}
