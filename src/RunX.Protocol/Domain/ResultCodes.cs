namespace RunX.Protocol.Domain;

/// <summary>
/// Коды результата NEX. Код со старшим битом (<see cref="NexResult.ErrorMask"/>) означает ошибку,
/// то же число без этого бита является его успешным вариантом.
/// </summary>
public static class ResultCodes
{
    /// <summary>
    /// Неизвестный код базового протокола. Тем же числом без бита ошибки записывается успех,
    /// поэтому при ответе без бита ошибки используется <see cref="CoreSuccess"/>.
    /// </summary>
    public const uint CoreUnknown = 0x00010001;

    /// <summary>
    /// Успех: код результата без бита ошибки. Совпадает числом с <see cref="CoreUnknown"/>:
    /// значения различает только старший бит (<see cref="NexResult.ErrorMask"/>).
    /// </summary>
    public const uint CoreSuccess = 0x00010001;

    /// <summary>Метод не реализован.</summary>
    public const uint CoreNotImplemented = 0x00010002;

    /// <summary>Доступ запрещён.</summary>
    public const uint CoreAccessDenied = 0x00010006;

    /// <summary>Недопустимый аргумент.</summary>
    public const uint CoreInvalidArgument = 0x0001000A;

    /// <summary>Недопустимый PID.</summary>
    public const uint RendezVousInvalidPID = 0x0003006B;

    /// <summary>Сессия не существует.</summary>
    public const uint RendezVousSessionVoid = 0x00030073;

    /// <summary>Сессия заполнена.</summary>
    public const uint RendezVousSessionFull = 0x000300C8;

    /// <summary>Недостаточно прав.</summary>
    public const uint RendezVousPermissionDenied = 0x000300D9;

    /// <summary>Токен аутентификации не разобран.</summary>
    public const uint AuthTokenParseError = 0x00680002;

    /// <summary>Неизвестная ошибка аутентификации.</summary>
    public const uint AuthUnknown = 0x0068000E;
}
