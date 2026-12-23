using System.Globalization;

namespace RunX.Npln.Domain;

/// <summary>
/// Маркер позиции в потоке сообщений лобби вида {"v":1,"t":"<мс>-<n>"}: время в миллисекундах и счётчик
/// внутри одной миллисекунды. Каждый следующий маркер строго больше предыдущего, а клиент отбрасывает
/// всё, что старее последнего виденного маркера. Поток открывается таким маркером вместе с сигналом удержания.
/// </summary>
public readonly record struct NplnMessageCursor(long Milliseconds, int Sequence)
{
    /// <summary>Начальный маркер: меньше любого выданного.</summary>
    public static NplnMessageCursor Start { get; } = new(0, 0);

    /// <summary>Следующий маркер: новое время сбрасывает счётчик, то же время увеличивает его.</summary>
    public NplnMessageCursor Next(long nowMilliseconds) =>
        nowMilliseconds > Milliseconds ? new NplnMessageCursor(nowMilliseconds, 0) : new NplnMessageCursor(Milliseconds, Sequence + 1);

    /// <summary>Текст маркера в том виде, в каком его читает клиент.</summary>
    public string Text =>
        "{\"v\":1,\"t\":\"" + Milliseconds.ToString(CultureInfo.InvariantCulture) + "-" + Sequence.ToString(CultureInfo.InvariantCulture) + "\"}";
}
