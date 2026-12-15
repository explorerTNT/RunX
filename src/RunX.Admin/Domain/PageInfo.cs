namespace RunX.Admin.Domain;

/// <summary>
/// Сведения о странице списка без самих записей: нужны ссылкам пагинации.
/// </summary>
/// <param name="Number">Номер страницы, начиная с единицы.</param>
/// <param name="Size">Размер страницы.</param>
/// <param name="TotalItems">Общее число записей во всех страницах.</param>
/// <param name="TotalPages">Общее число страниц, может быть нулём для пустого списка.</param>
public sealed record PageInfo(int Number, int Size, int TotalItems, int TotalPages)
{
    /// <summary>Есть ли предыдущая страница.</summary>
    public bool HasPrevious => Number > 1;

    /// <summary>Есть ли следующая страница.</summary>
    public bool HasNext => Number < TotalPages;
}
