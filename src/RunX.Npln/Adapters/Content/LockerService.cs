using Grpc.Core;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Служба nn.npln.toyohr.v1.Locker: шкафчики площади и их фотографии. Вид списка игра выбирает полем
/// type: всё, где есть photo, это фотографии, остальное шкафчики.
/// </summary>
public sealed class LockerService(PlazaCatalog plaza) : Locker.LockerBase
{
    private static readonly IReadOnlySet<NplnPlazaKind> Lockers = new HashSet<NplnPlazaKind> { NplnPlazaKind.Locker };
    private static readonly IReadOnlySet<NplnPlazaKind> Photos = new HashSet<NplnPlazaKind> { NplnPlazaKind.LockerPhoto };

    public override Task<IkasuDocumentResponse> IkasuDocument(IkasuDocumentRequest request, ServerCallContext context) =>
        NplnContentErrors.AnswerAsync(async () =>
        {
            await plaza.VoteAsync(request.Name, NplnCalls.RequireUser(context).UserName!, context.CancellationToken).ConfigureAwait(false);
            return new IkasuDocumentResponse();
        });

    public override Task<SelectDocumentsResponse> SelectDocuments(SelectDocumentsRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        var photos = (request.Type ?? string.Empty).Contains("photo", StringComparison.OrdinalIgnoreCase);
        return NplnContentErrors.AnswerAsync(async () =>
        {
            var response = new SelectDocumentsResponse();
            response.Documents.AddRange(await plaza.SelectAsync(request, photos ? Photos : Lockers, context.CancellationToken).ConfigureAwait(false));
            return response;
        });
    }

    public override Task<LockerRegisterDocumentResponse> RegisterDocument(LockerRegisterDocumentRequest request, ServerCallContext context) =>
        NplnContentErrors.AnswerAsync(async () =>
        {
            await plaza.RegisterAsync(request.Name, NplnPlazaKind.Locker, null, NplnCalls.RequireUser(context).UserName!, context.CancellationToken).ConfigureAwait(false);
            return new LockerRegisterDocumentResponse();
        });
}
