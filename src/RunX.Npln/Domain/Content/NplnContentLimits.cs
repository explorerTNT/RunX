namespace RunX.Npln.Domain.Content;

/// <summary>Границы хранилища записей игрока: размер, количество и память на одного игрока.</summary>
public static class NplnContentLimits
{
    /// <summary>Операций записи в одной фиксации.</summary>
    public const int OperationsPerCommit = 100;

    /// <summary>Размер полей одного документа в кодировке протокола. Сохранение типичного игрока укладывается.</summary>
    public const int DocumentBytes = 256 * 1024;

    /// <summary>Предел полей облачного сохранения одного игрока: с запасом вчетверо к документу.</summary>
    public const int SaveRecordBytes = 4 * DocumentBytes;

    /// <summary>Суммарный размер вложений всего хранилища.</summary>
    public const int AttachmentBytesTotal = 64 * 1024 * 1024;

    /// <summary>Суммарный размер вложений одного игрока.</summary>
    public const int AttachmentBytesPerPlayer = 2 * 1024 * 1024;

    /// <summary>Документов во всём хранилище.</summary>
    public const int DocumentsTotal = 200_000;

    /// <summary>Документов в ответе на один запрос.</summary>
    public const int QueryResults = 300;

    /// <summary>Размер одной жалобы.</summary>
    public const int ReportBytes = 16 * 1024;

    /// <summary>Сколько последних жалоб держит сервер.</summary>
    public const int ReportsKept = 1000;

    /// <summary>Публикаций в одном ответе Locker и Canola. Игра опрашивает список каждые 8 секунд, пока не получит ответ.</summary>
    public const int PlazaSelect = 32;

    /// <summary>Публикаций в индексе площади: старейшие вытесняются.</summary>
    public const int PlazaIndex = 5000;
}
