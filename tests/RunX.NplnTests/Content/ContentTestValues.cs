using Google.Protobuf;
using Grpc.Core;
using Nn.Npln.Common;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Content;

/// <summary>Значения и операции протокола ugcstore для тестов записей игрока.</summary>
internal static class ContentTestValues
{
    /// <summary>Имя документа так, как его пишет игра: с псевдонимом тенанта.</summary>
    public const string CurrentDocuments = "tenants/current/documents/";

    public static Value Text(string value) => new() { StringValue = value };

    public static Value Number(long value) => new() { IntegerValue = value };

    public static Value Real(double value) => new() { DoubleValue = value };

    public static Value Flag(bool value) => new() { BooleanValue = value };

    public static MapValue Map(params (string Key, Value Value)[] fields)
    {
        var map = new MapValue();
        foreach (var (key, value) in fields)
        {
            map.Fields[key] = value;
        }

        return map;
    }

    /// <summary>Имя документа под настоящим тенантом: так сервер подписывает ответы.</summary>
    public static string DocumentName(string path) => NplnTestServer.TenantResource + "/documents/" + path;

    public static WriteOperation Update(string path, params (string Key, Value Value)[] fields) => new()
    {
        UpdateDocument = new UpdateDocumentRequest { Document = new Document { Name = CurrentDocuments + path, Fields = Map(fields) } },
    };

    public static WriteOperation Delete(string path) => new() { DeleteDocument = new DeleteDocumentRequest { Name = CurrentDocuments + path } };

    public static CommitDocumentsRequest Commit(params WriteOperation[] operations)
    {
        var request = new CommitDocumentsRequest { Tenant = NplnNames.CurrentTenant };
        request.WriteOperations.AddRange(operations);
        return request;
    }

    /// <summary>Все ответы серверного потока.</summary>
    public static async Task<List<T>> ReadAllAsync<T>(IAsyncStreamReader<T> stream)
    {
        var items = new List<T>();
        while (await stream.MoveNext(CancellationToken.None))
        {
            items.Add(stream.Current);
        }

        return items;
    }
}
