using System.Text;

namespace RunX.Npln.Domain;

/// <summary>
/// Метка типа сообщения для журнала. Протокольная константа (например, NplnLogin) выводится как есть,
/// всё остальное заменяется длиной: поле заполняет клиент, и в нём могут оказаться данные игрока.
/// </summary>
public static class NplnMessageTypeLabel
{
    private const int MaxConstantLength = 40;

    public static string Of(string? messageType)
    {
        var name = NplnNames.LastSegment(messageType ?? string.Empty);
        var isConstant = name.Length is > 0 and <= MaxConstantLength && name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
        return isConstant ? name : "<" + Encoding.UTF8.GetByteCount(name) + " bytes>";
    }
}
