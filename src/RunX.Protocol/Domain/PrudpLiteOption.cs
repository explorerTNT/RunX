namespace RunX.Protocol.Domain;

/// <summary>
/// Идентификаторы опций пакета PRUDP-Lite. Опция имеет вид [id u8][длина u8][значение].
/// Неизвестные идентификаторы сохраняются как есть.
/// </summary>
public enum PrudpLiteOption : byte
{
    /// <summary>Младшая версия PRUDP и набор поддерживаемых функций.</summary>
    Support = 0,

    /// <summary>Подпись соединения сервера (SYN с подтверждением).</summary>
    ConnectionSignature = 1,

    /// <summary>Подпись отправителя (CONNECT без подтверждения).</summary>
    ConnectionSignatureLite = 128,
}
