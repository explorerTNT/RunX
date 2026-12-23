namespace RunX.Npln.Adapters.Content;

/// <summary>Метки для журнала из присланного игрой текста: в журнал попадают только технические имена.</summary>
public static class NplnLogLabels
{
    private const int MaximumLength = 40;

    /// <summary>
    /// Техническое имя (вид события, категория): только буквы, цифры, дефис и подчёркивание, до 40 знаков.
    /// Всё остальное заменяется длиной, чтобы персональный текст не попал в журнал.
    /// </summary>
    public static string Kind(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "<empty>";
        }

        var plain = text.Length <= MaximumLength && text.All(symbol => char.IsAsciiLetterOrDigit(symbol) || symbol is '-' or '_');
        return plain ? text : "<" + text.Length + " chars>";
    }
}
