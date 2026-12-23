namespace RunX.Npln.Domain.Content;

/// <summary>
/// Запись хранилища по одному пути: документ, вложение и владелец публикации площади.
/// Публикации площади названы идентификатором UUID, а не игроком, поэтому их владелец (первый записавший)
/// хранится отдельно. Запись без всех трёх частей означает отсутствие.
/// </summary>
public sealed record NplnDocumentEntry(NplnStoredDocument? Document, NplnAttachment? Attachment, string? Owner)
{
    public static readonly NplnDocumentEntry Absent = new(null, null, null);

    public bool IsEmpty => Document is null && Attachment is null && Owner is null;

    public int AttachmentSize => Attachment?.Size ?? 0;
}
