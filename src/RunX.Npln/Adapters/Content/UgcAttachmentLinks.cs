using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Ugcstore.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Адреса загрузки и скачивания вложений. Настоящий сервер отдаёт файлы отдельным HTTP-адресом.
/// У каркаса RunX такого маршрута нет, и его имя не заявлено в белом списке модуля консоли, поэтому
/// адреса не выдаются: каждый вызов честно отказывает, вместо того чтобы дать адрес, по которому
/// нечем ответить. Заглушка снимается здесь и только здесь: остальная работа с вложениями
/// (запись в фиксации, снятие, пределы) уже сделана.
/// </summary>
public sealed class UgcAttachmentLinks(NplnTenant tenant, INplnDocumentStore documents, ILogger<UgcAttachmentLinks> logger)
{
    public Task<IssueUploadUriResponse> IssueUploadAsync(IssueUploadUriRequest request)
    {
        if (NplnNames.ResolveTenant(request.Tenant, tenant) != tenant.ResourceName)
        {
            throw NplnContentException.InvalidArgument("wrong tenant");
        }

        logger.LogInformation("Ugcstore IssueUploadUri: адрес загрузки не выдаётся (resumable: {Resumable})", request.Resumable);
        if (request.Resumable)
        {
            throw NplnContentException.Unimplemented("resumable upload");
        }

        throw NplnContentException.Unimplemented("attachment upload is not served by this server");
    }

    /// <summary>Без вложения ответ NotFound, с вложением честный отказ: скачать его этот сервер не отдаст.</summary>
    public async Task<IssueAttachmentUriResponse> IssueDownloadAsync(IssueAttachmentUriRequest request, CancellationToken cancellationToken)
    {
        var path = NplnContentNames.DocumentPath(request.Parent, tenant);
        var entry = await documents.EntryAsync(path, cancellationToken).ConfigureAwait(false);
        if (entry.Attachment is null)
        {
            throw NplnContentException.NotFound("Attachment", path);
        }

        logger.LogInformation("Ugcstore IssueAttachmentUri: адрес скачивания не выдаётся");
        throw NplnContentException.Unimplemented("attachment download is not served by this server");
    }

    /// <summary>
    /// Набор адресов в одну двунаправленную цепочку. Отказать одной позиции в цепочке нельзя,
    /// поэтому каждой позиции отвечает пустой адрес, как отсутствующему вложению.
    /// </summary>
    public async Task IssueDownloadsAsync(IAsyncStreamReader<IssueAttachmentUriRequest> requests, IServerStreamWriter<IssueAttachmentUriResponse> responses, CancellationToken cancellationToken)
    {
        while (await requests.MoveNext(cancellationToken).ConfigureAwait(false))
        {
            // Имя разбирается и здесь: неверное имя прерывает цепочку отказом, как в одиночном вызове.
            _ = NplnContentNames.DocumentPath(requests.Current.Parent, tenant);
            await responses.WriteAsync(new IssueAttachmentUriResponse { Uri = string.Empty }, cancellationToken).ConfigureAwait(false);
        }

        logger.LogInformation("Ugcstore BulkIssueAttachmentUri: адреса скачивания не выдаются");
    }
}
