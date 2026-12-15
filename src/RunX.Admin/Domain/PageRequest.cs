namespace RunX.Admin.Domain;

/// <summary>
/// Запрос страницы списка. Номер начинается с единицы, размер ограничен сверху, чтобы
/// слишком большая страница не нагружала память и базу.
/// </summary>
public sealed record PageRequest
{
    /// <summary>Размер страницы по умолчанию.</summary>
    public const int DefaultSize = 25;

    /// <summary>Максимальный размер страницы.</summary>
    public const int MaxSize = 100;

    /// <summary>Создаёт запрос: номер не меньше единицы, размер в пределах от 1 до <see cref="MaxSize"/>.</summary>
    public PageRequest(int number = 1, int size = DefaultSize)
    {
        Number = Math.Max(1, number);
        Size = Math.Clamp(size, 1, MaxSize);
    }

    /// <summary>Номер страницы, начиная с единицы.</summary>
    public int Number { get; }

    /// <summary>Число записей на странице.</summary>
    public int Size { get; }

    /// <summary>Смещение первой записи страницы в общем списке.</summary>
    public int Offset => (Number - 1) * Size;
}
