using RunX.Npln.Domain.Content;

namespace RunX.Npln.Ports.Content;

/// <summary>Состояние документов игрока на момент фиксации: только чтение, для проверки фиксации.</summary>
public interface INplnDocumentState
{
    /// <summary>Запись по пути. Для отсутствующего пути запись пуста.</summary>
    NplnDocumentEntry Find(string path);

    /// <summary>Число непустых записей.</summary>
    int Count { get; }

    /// <summary>Суммарный размер вложений.</summary>
    long AttachmentBytesTotal { get; }

    /// <summary>Суммарный размер вложений игрока: в его документах и его публикациях.</summary>
    long AttachmentBytesOf(string userName);
}
