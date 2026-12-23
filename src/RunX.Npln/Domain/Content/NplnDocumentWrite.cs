namespace RunX.Npln.Domain.Content;

/// <summary>Одна операция записи в фиксации документов. Фиксация применяется целиком или не применяется вовсе.</summary>
public abstract record NplnDocumentWrite
{
    private NplnDocumentWrite()
    {
    }

    /// <summary>
    /// Запись документа. Пустая маска заменяет все поля, иначе меняются только поля маски:
    /// поле берётся из присланных полей, а его отсутствие в них удаляет поле.
    /// </summary>
    public sealed record Update(string Path, NplnValue.Map Fields, IReadOnlyList<string> Mask, NplnWriteCondition? Condition) : NplnDocumentWrite;

    /// <summary>Удаление документа вместе с вложением.</summary>
    public sealed record Delete(string Path, NplnWriteCondition? Condition) : NplnDocumentWrite;

    /// <summary>Преобразования полей существующего документа (или нового пустого).</summary>
    public sealed record Transform(string Path, IReadOnlyList<NplnFieldChange> Changes) : NplnDocumentWrite;

    /// <summary>Вложение в теле запроса. Условие сравнивается с наличием вложения, а не документа.</summary>
    public sealed record PutAttachment(string Path, ReadOnlyMemory<byte> Body, string MimeType, bool? MustExist) : NplnDocumentWrite;

    /// <summary>Снятие вложения. Снять отсутствующее вложение не ошибка: игра посылает такое снятие регулярно.</summary>
    public sealed record DropAttachment(string Path, bool Force) : NplnDocumentWrite;

    /// <summary>Вложение, загруженное ранее по выданному адресу.</summary>
    public sealed record ImportAttachment(string Path, string Uri, string MimeType) : NplnDocumentWrite;
}
