using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>Короткие имена документов: код устойчиво выводится из пути, поэтому у документа одно имя.</summary>
public sealed class UgcShortAliases(NplnTenant tenant, INplnDocumentStore documents, INplnUgcStore ugc, NplnShortCodes codes)
{
    public async Task<DocumentShortAlias> CreateAsync(CreateDocumentShortAliasRequest request, string caller, CancellationToken cancellationToken)
    {
        var path = NplnContentNames.DocumentPath(request.DocumentShortAlias?.Document, tenant);
        var entry = await documents.EntryAsync(path, cancellationToken).ConfigureAwait(false);
        if (entry.Document is null)
        {
            throw NplnContentException.NotFound("Document", path);
        }

        // Имя документу даёт только его владелец: иначе чужой документ можно открыть коротким кодом.
        if (!NplnDocumentAccess.Owns(caller, path, entry))
        {
            throw NplnContentException.PermissionDenied("only the document owner may create an alias");
        }

        var code = codes.Alias(path);
        var name = NplnContentNames.DocumentShortAlias(NplnNames.ResolveTenant(request.Parent.TrimEnd('/'), tenant), code);
        var scope = request.DocumentShortAlias?.Scope ?? string.Empty;
        await ugc.SaveShortAliasAsync(new NplnShortAlias(code, name, path, scope, caller), cancellationToken).ConfigureAwait(false);
        return new DocumentShortAlias { Name = name, Document = NplnContentNames.Document(tenant.ResourceName, path), Scope = scope };
    }

    public async Task<DocumentShortAlias> GetAsync(GetDocumentShortAliasRequest request, CancellationToken cancellationToken)
    {
        return await ResolveAsync(request.Name, cancellationToken).ConfigureAwait(false)
            ?? throw NplnContentException.NotFound("DocumentShortAlias", request.Name);
    }

    public async Task<BulkGetDocumentShortAliasesResponse> GetManyAsync(BulkGetDocumentShortAliasesRequest request, CancellationToken cancellationToken)
    {
        if (request.Requests.Count > NplnContentLimits.QueryResults)
        {
            throw NplnContentException.InvalidArgument($"at most {NplnContentLimits.QueryResults} aliases");
        }

        var response = new BulkGetDocumentShortAliasesResponse();
        foreach (var single in request.Requests)
        {
            var result = new BulkGetDocumentShortAliasesResult { Missing = single.Name };
            var alias = await ResolveAsync(single.Name, cancellationToken).ConfigureAwait(false);
            if (alias is not null)
            {
                result.Found = alias;
            }

            response.Results.Add(result);
        }

        return response;
    }

    /// <summary>Короткое имя по имени ресурса. null, если код неизвестен или документ уже удалён.</summary>
    private async Task<DocumentShortAlias?> ResolveAsync(string? name, CancellationToken cancellationToken)
    {
        var code = NplnShortCodes.Normalize(name);
        if (code.Length == 0)
        {
            return null;
        }

        var alias = await ugc.FindShortAliasAsync(code, cancellationToken).ConfigureAwait(false);
        if (alias is null || await documents.FindAsync(NplnDocumentArea.Player, alias.Path, cancellationToken).ConfigureAwait(false) is null)
        {
            return null;
        }

        return new DocumentShortAlias { Name = alias.Name, Document = NplnContentNames.Document(tenant.ResourceName, alias.Path), Scope = alias.Scope };
    }
}
