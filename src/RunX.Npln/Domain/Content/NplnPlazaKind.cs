namespace RunX.Npln.Domain.Content;

/// <summary>Вид публикации площади: что показывает игра в списке Locker и Canola.</summary>
public enum NplnPlazaKind
{
    /// <summary>Шкафчик игрока.</summary>
    Locker = 0,

    /// <summary>Фотография из шкафчика.</summary>
    LockerPhoto = 1,

    /// <summary>Рисунок со станции площади.</summary>
    Drawing = 2,

    /// <summary>Колоды Tableturf.</summary>
    Deck = 3,
}
