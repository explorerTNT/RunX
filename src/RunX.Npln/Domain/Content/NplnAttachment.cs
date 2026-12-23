namespace RunX.Npln.Domain.Content;

/// <summary>Вложение документа (рисунок, фотография, повтор): байты и их тип.</summary>
public sealed record NplnAttachment(ReadOnlyMemory<byte> Body, string MimeType)
{
    public int Size => Body.Length;
}
