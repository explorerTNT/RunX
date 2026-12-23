using Grpc.Core;
using Nn.Npln.Gamesync.V1;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Служба nn.npln.gamesync.v1.Gamesync: почтовый ящик сигналов между консолями. Игра подключается
/// к ней отдельным соединением по адресу из документа сессии и держит поток KeepUserSession.
/// </summary>
public sealed class GamesyncService(NplnGamesyncTokenCommands tokens, NplnDocumentCommands documents, NplnKeepUserSessionFactory keep)
    : Gamesync.GamesyncBase
{
    public override Task<IssueTokenResponse> IssueToken(IssueTokenRequest request, ServerCallContext context) =>
        tokens.IssueAsync(request, context);

    public override Task<RefreshTokenResponse> RefreshToken(RefreshTokenRequest request, ServerCallContext context) =>
        tokens.RefreshAsync(request, context);

    public override Task<Document> GetDocument(GetDocumentRequest request, ServerCallContext context) =>
        documents.GetAsync(request, context);

    public override Task<ReadDocumentsResponse> ReadDocuments(ReadDocumentsRequest request, ServerCallContext context) =>
        documents.ReadAsync(request, context);

    public override Task<ListDocumentsResponse> ListDocuments(ListDocumentsRequest request, ServerCallContext context) =>
        documents.ListAsync(request, context);

    public override Task<QueryCollectionIdsResponse> QueryCollectionIds(QueryCollectionIdsRequest request, ServerCallContext context) =>
        documents.CollectionIdsAsync(request, context);

    public override Task<WriteDocumentsResponse> WriteDocuments(WriteDocumentsRequest request, ServerCallContext context) =>
        documents.WriteAsync(request, context);

    public override Task<LazyWriteDocumentsResponse> LazyWriteDocuments(LazyWriteDocumentsRequest request, ServerCallContext context) =>
        documents.LazyWriteAsync(request, context);

    public override Task<BeginTransactionResponse> BeginTransaction(BeginTransactionRequest request, ServerCallContext context) =>
        documents.BeginAsync(request, context);

    public override Task<CommitTransactionResponse> CommitTransaction(CommitTransactionRequest request, ServerCallContext context) =>
        documents.CommitAsync(request, context);

    public override Task<Google.Protobuf.WellKnownTypes.Empty> RollbackTransaction(RollbackTransactionRequest request, ServerCallContext context) =>
        documents.RollbackAsync(request, context);

    public override Task KeepUserSession(
        IAsyncStreamReader<KeepUserSessionRequest> requestStream,
        IServerStreamWriter<KeepUserSessionResponse> responseStream,
        ServerCallContext context) =>
        keep.RunAsync(requestStream, responseStream, context);

    public override Task<Round> CreateRound(CreateRoundRequest request, ServerCallContext context) =>
        documents.CreateRoundAsync(request, context);
}
