namespace RunX.Npln.Domain.Content;

/// <summary>Одно преобразование поля документа в фиксации.</summary>
public sealed record NplnFieldChange(string Path, NplnFieldChange.Kind Transform, NplnValue? Operand)
{
    /// <summary>Вид преобразования.</summary>
    public enum Kind
    {
        /// <summary>Записать время запроса.</summary>
        RequestTime = 0,

        /// <summary>Прибавить число: сумма целых остаётся целой, иначе получается double.</summary>
        Increment = 1,

        /// <summary>Оставить большее из текущего и присланного значения.</summary>
        Maximum = 2,

        /// <summary>Оставить меньшее из текущего и присланного значения.</summary>
        Minimum = 3,
    }
}
