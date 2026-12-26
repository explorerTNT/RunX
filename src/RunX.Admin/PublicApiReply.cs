namespace RunX.Admin;

/// <summary>
/// Ответ публичных маршрутов: <c>{"ok":true}</c> при успехе, а при ошибке ещё код и текст
/// (<c>{"ok":false,"error":"...","message":"..."}</c>). Поля ошибки в успешный ответ
/// не попадают: null-поля опускаются настройками <see cref="PublicApiJson.Writing"/>.
/// </summary>
/// <param name="Ok">true, если запрос выполнен.</param>
/// <param name="Error">Код ошибки или null при успехе.</param>
/// <param name="Message">Текст ошибки по-русски для показа на странице или null при успехе.</param>
public sealed record PublicApiReply(bool Ok, string? Error, string? Message)
{
    /// <summary>Успешный ответ.</summary>
    public static PublicApiReply Success { get; } = new(true, null, null);
}
