namespace RunX.Admin.Domain;

/// <summary>
/// Страница списка: записи и сведения о разбиении. Пустая страница для нуля записей
/// всегда имеет номер единица.
/// </summary>
/// <typeparam name="T">Тип записи.</typeparam>
public sealed class Page<T>
{
    private Page(IReadOnlyList<T> items, PageInfo info)
    {
        Items = items;
        Info = info;
    }

    /// <summary>Записи страницы.</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>Сведения о разбиении на страницы.</summary>
    public PageInfo Info { get; }

    /// <summary>Собирает страницу из уже отобранных записей по запросу и общему числу записей.</summary>
    public static Page<T> Create(IReadOnlyList<T> items, PageRequest request, int totalItems)
    {
        ArgumentNullException.ThrowIfNull(items);

        var totalPages = totalItems <= 0 ? 0 : (int)Math.Ceiling(totalItems / (double)request.Size);
        var number = totalPages == 0 ? 1 : request.Number;
        return new Page<T>(items, new PageInfo(number, request.Size, totalItems, totalPages));
    }

    /// <summary>Пустая страница по запросу.</summary>
    public static Page<T> Empty(PageRequest request) => Create([], request, 0);
}
