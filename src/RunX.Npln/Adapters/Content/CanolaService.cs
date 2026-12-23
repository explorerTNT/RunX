using Grpc.Core;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.toyohr.v1.Canola: рисунки со станции площади и колоды Tableturf. Вид списка игра
/// выбирает полем type: всё, где есть deck, это колоды, остальное рисунки.
/// </summary>
public sealed class CanolaService(PlazaCatalog plaza) : Canola.CanolaBase
{
    private static readonly IReadOnlySet<NplnPlazaKind> Drawings = new HashSet<NplnPlazaKind> { NplnPlazaKind.Drawing };
    private static readonly IReadOnlySet<NplnPlazaKind> Decks = new HashSet<NplnPlazaKind> { NplnPlazaKind.Deck };

    public override Task<IkasuDocumentResponse> IkasuDocument(IkasuDocumentRequest request, ServerCallContext context) =>
        NplnContentErrors.AnswerAsync(async () =>
        {
            await plaza.VoteAsync(request.Name, NplnCalls.RequireUser(context).UserName!, context.CancellationToken).ConfigureAwait(false);
            return new IkasuDocumentResponse();
        });

    public override Task<SelectDocumentsResponse> SelectDocuments(SelectDocumentsRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        var decks = (request.Type ?? string.Empty).Contains("deck", StringComparison.OrdinalIgnoreCase);
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var response = new SelectDocumentsResponse();
            response.Documents.AddRange(await plaza.SelectAsync(request, decks ? Decks : Drawings, context.CancellationToken).ConfigureAwait(false));
            return response;
        });
    }

    public override Task<CanolaRegisterDocumentResponse> RegisterDocument(CanolaRegisterDocumentRequest request, ServerCallContext context) =>
        NplnContentErrors.AnswerAsync(async () =>
        {
            await plaza.RegisterAsync(request.Name, NplnPlazaKind.Drawing, request.TweetId, NplnCalls.RequireUser(context).UserName!, context.CancellationToken).ConfigureAwait(false);
            return new CanolaRegisterDocumentResponse();
        });
}
