using System.Security.Cryptography;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Gamesync.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Документы службы сессий: чтение, запись и транзакции. Служба работает почтовым ящиком
/// сигналов между консолями, поэтому читать и писать в него может только подключённый
/// участник комнаты с токеном сессии этого сервера.
/// </summary>
public sealed class NplnDocumentCommands(NplnSessionRunner runner, NplnSessionTokenIssuer tokens, TimeProvider clock)
{
    public Task<Document> GetAsync(GetDocumentRequest request, ServerCallContext context) =>
        Read(context, (state, room, reader) => DocumentOf(request.Name, state.Documents.Read(room, reader, request.Name), state.Now));

    public Task<ReadDocumentsResponse> ReadAsync(ReadDocumentsRequest request, ServerCallContext context) =>
        Read(context, (state, room, reader) =>
        {
            var response = new ReadDocumentsResponse { ReadTime = Timestamp.FromDateTimeOffset(state.Now) };
            foreach (var name in request.Documents)
            {
                response.Results.Add(new ReadResult { Found = DocumentOf(name, state.Documents.Read(room, reader, name), state.Now) });
            }

            return response;
        });

    public Task<ListDocumentsResponse> ListAsync(ListDocumentsRequest request, ServerCallContext context) =>
        Read(context, (state, room, reader) =>
        {
            var response = new ListDocumentsResponse();
            foreach (var name in state.Documents.Collection(room, request.Parent))
            {
                response.Documents.Add(DocumentOf(name, state.Documents.Read(room, reader, name), state.Now));
            }

            return response;
        });

    public Task<QueryCollectionIdsResponse> CollectionIdsAsync(QueryCollectionIdsRequest request, ServerCallContext context) =>
        Read(context, (state, room, _) =>
        {
            var response = new QueryCollectionIdsResponse();
            response.CollectionIds.AddRange(state.Documents.CollectionIds(room, request.Document));
            return response;
        });

    public Task<WriteDocumentsResponse> WriteAsync(WriteDocumentsRequest request, ServerCallContext context) =>
        Write(context, request.WriteOperations, (results, now) => new WriteDocumentsResponse { WriteResults = { results }, CommitTime = Timestamp.FromDateTimeOffset(now) });

    /// <summary>Ленимая запись: те же слияния и преобразования, ответ без результатов.</summary>
    public Task<LazyWriteDocumentsResponse> LazyWriteAsync(LazyWriteDocumentsRequest request, ServerCallContext context)
    {
        var operations = new List<WriteOperation>();
        foreach (var lazy in request.WriteOperations)
        {
            var operation = new WriteOperation();
            switch (lazy.OperationTypeCase)
            {
                case LazyWriteOperation.OperationTypeOneofCase.MergeDocument:
                    operation.MergeDocument = lazy.MergeDocument;
                    break;
                case LazyWriteOperation.OperationTypeOneofCase.TransformDocument:
                    operation.TransformDocument = lazy.TransformDocument;
                    break;
            }

            operations.Add(operation);
        }

        return Write(context, operations, (_, now) => new LazyWriteDocumentsResponse { CommitTime = Timestamp.FromDateTimeOffset(now) });
    }

    public Task<BeginTransactionResponse> BeginAsync(BeginTransactionRequest request, ServerCallContext context)
    {
        _ = Reader(context);
        return Task.FromResult(new BeginTransactionResponse { Transaction = ByteString.CopyFrom(RandomNumberGenerator.GetBytes(16)) });
    }

    /// <summary>Коммит применяется как обычная запись: чтение в транзакции видит текущее состояние.</summary>
    public Task<CommitTransactionResponse> CommitAsync(CommitTransactionRequest request, ServerCallContext context) =>
        Write(context, request.WriteOperations, (results, now) => new CommitTransactionResponse { WriteResults = { results }, CommitTime = Timestamp.FromDateTimeOffset(now) });

    public Task<Empty> RollbackAsync(RollbackTransactionRequest request, ServerCallContext context)
    {
        _ = Reader(context);
        return Task.FromResult(new Empty());
    }

    /// <summary>Назначение раунда неизвестно: ответ повторяет запрос, как единственный безопасный ответ.</summary>
    public Task<Round> CreateRoundAsync(CreateRoundRequest request, ServerCallContext context)
    {
        _ = Reader(context);
        return Task.FromResult(request.Round ?? new Round());
    }

    private Task<T> Read<T>(ServerCallContext context, Func<NplnSessionState, NplnRoom, string, T> read)
    {
        var credential = Reader(context);
        return runner.RunAsync(state => read(state, RequireRoom(state, credential), credential.UserSessionId));
    }

    private Task<T> Write<T>(ServerCallContext context, IReadOnlyList<WriteOperation> operations, Func<List<WriteResult>, DateTimeOffset, T> response)
    {
        var credential = Reader(context);
        return runner.RunAsync(state =>
        {
            var results = NplnDocumentWrites.Apply(state, RequireRoom(state, credential), credential.UserSessionId, operations);
            return response(results, state.Now);
        });
    }

    private NplnSessionCredential Reader(ServerCallContext context) =>
        tokens.ReadSession(NplnBearers.Read(context), clock.GetUtcNow())
            ?? throw NplnErrors.Unauthenticated("a gamesync session token is required");

    private static NplnRoom RequireRoom(NplnSessionState state, NplnSessionCredential credential) =>
        state.Rooms.Find(credential.GameSessionId)
            ?? throw NplnRefusals.ToRpc(new NplnSessionRefusal(NplnRefusal.Expired, "The game session has expired.", "GameSession", credential.GameSessionId));

    private static Document DocumentOf(string name, Nn.Npln.Common.MapValue fields, DateTimeOffset now) => new()
    {
        Name = name,
        Fields = fields,
        CreateTime = Timestamp.FromDateTimeOffset(now),
        UpdateTime = Timestamp.FromDateTimeOffset(now),
    };
}
