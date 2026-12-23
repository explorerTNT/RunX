using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Индекс площади для Locker и Canola: какие документы опубликованы в площади, кто их владелец
/// и кто голосовал «Свежо!». Сам индекс не хранит содержимого: при отборе документы читаются из хранилища,
/// поэтому удалённый документ бесследно выпадает из списка.
/// </summary>
public sealed class PlazaCatalog(NplnTenant tenant, INplnDocumentStore documents, INplnUgcStore ugc, TimeProvider clock, ILogger<PlazaCatalog> logger)
{
    private static readonly IReadOnlySet<string> NoFriends = new HashSet<string>(StringComparer.Ordinal);
    private static readonly IReadOnlySet<string> NoVoters = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Публикация документа в площади. Публиковать может только владелец документа.</summary>
    public async Task RegisterAsync(string? name, NplnPlazaKind fallbackKind, string? tweetId, string caller, CancellationToken cancellationToken)
    {
        var path = NplnContentNames.DocumentPath(name, tenant);
        var entry = await documents.EntryAsync(path, cancellationToken).ConfigureAwait(false);
        if (entry.Document is null)
        {
            throw NplnContentException.NotFound("Document", name ?? string.Empty);
        }

        if (!NplnDocumentAccess.Owns(caller, path, entry))
        {
            throw NplnContentException.PermissionDenied("not your document");
        }

        var kind = NplnContentPaths.PlazaKind(path) ?? fallbackKind;
        await ugc.UpdatePlazaAsync(path, existing => new NplnPlazaEntry(
            path,
            kind,
            caller,
            string.IsNullOrEmpty(tweetId) ? existing?.TweetId : tweetId,
            existing?.Fresh ?? 0,
            existing?.Voters ?? NoVoters,
            clock.GetUtcNow()), cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Plaza RegisterDocument: публикация вида {Kind}", kind);
    }

    /// <summary>Голос «Свежо!»: один игрок считается один раз. Число голосов переписывается в поле документа IkasuNum.</summary>
    public async Task VoteAsync(string? name, string caller, CancellationToken cancellationToken)
    {
        var path = NplnContentNames.DocumentPath(name, tenant);
        var entry = await documents.EntryAsync(path, cancellationToken).ConfigureAwait(false);
        if (entry.Document is null)
        {
            throw NplnContentException.NotFound("Document", name ?? string.Empty);
        }

        long? fresh = null;
        await ugc.UpdatePlazaAsync(path, existing =>
        {
            var voters = existing?.Voters ?? NoVoters;
            if (voters.Contains(caller))
            {
                return null;
            }

            fresh = (existing?.Fresh ?? 0) + 1;
            return new NplnPlazaEntry(
                path,
                existing?.Kind ?? NplnContentPaths.PlazaKind(path) ?? NplnPlazaKind.Drawing,
                existing?.Owner ?? entry.Owner ?? NplnDocumentAccess.UserOf(path) ?? caller,
                existing?.TweetId,
                fresh.Value,
                voters.Append(caller).ToHashSet(StringComparer.Ordinal),
                clock.GetUtcNow());
        }, cancellationToken).ConfigureAwait(false);
        if (fresh is not { } count)
        {
            return;
        }

        // Время изменения документа не трогается: голос меняет только число, а игра сверяет update_time при записи.
        await documents.ModifyAsync(NplnDocumentArea.Player, path, (document, _) =>
            document is null ? null : document with { Fields = document.Fields.With("IkasuNum", NplnContentValues.Number(count)) }, cancellationToken).ConfigureAwait(false);
        logger.LogInformation("Plaza IkasuDocument: голос принят");
    }

    /// <summary>
    /// Документы площади заданных видов. Игра опрашивает список каждые 8 секунд, пока не получит ответ,
    /// поэтому пустой список тоже ответ.
    /// </summary>
    public async Task<IReadOnlyList<Document>> SelectAsync(SelectDocumentsRequest request, IReadOnlySet<NplnPlazaKind> kinds, CancellationToken cancellationToken)
    {
        var limit = NplnPlazaSelection.Limit(request.Params is null ? null : NplnValueCodec.ReadMap(request.Params), NplnContentLimits.PlazaSelect);
        var entries = await ugc.ListPlazaAsync(cancellationToken).ConfigureAwait(false);
        var selected = new List<Document>();
        foreach (var entry in NplnPlazaSelection.Order(entries.Where(entry => kinds.Contains(entry.Kind)), NoFriends).Take(limit))
        {
            var document = await documents.FindAsync(NplnDocumentArea.Player, entry.Path, cancellationToken).ConfigureAwait(false);
            if (document is not null)
            {
                selected.Add(NplnDocumentCodec.Write(document, NplnContentNames.Document(tenant.ResourceName, entry.Path)));
            }
        }

        logger.LogInformation("Plaza SelectDocuments: документов {Count}", selected.Count);
        return selected;
    }
}
