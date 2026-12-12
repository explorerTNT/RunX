namespace RunX.Protocol.Domain;

/// <summary>
/// Результат приёма фрагмента сообщения.
/// </summary>
public enum FragmentStatus
{
    /// <summary>Фрагмент не принят: вне порядка или повтор уже принятого.</summary>
    Ignored = 0,

    /// <summary>Фрагмент принят, сообщение ещё собирается.</summary>
    Assembling = 1,

    /// <summary>Сообщение собрано полностью.</summary>
    Complete = 2,

    /// <summary>Сообщение превысило предел размера: сборка сброшена.</summary>
    Overflow = 3,
}
