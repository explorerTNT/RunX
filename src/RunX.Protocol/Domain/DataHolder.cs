namespace RunX.Protocol.Domain;

/// <summary>
/// Обёртка именованной структуры («любые данные»). В линии: имя класса (строка NEX),
/// затем u32, равный размеру следующего буфера вместе с его префиксом длины, затем блоб
/// с префиксом u32, содержимым которого является структура в своей рамке.
/// </summary>
public sealed class DataHolder
{
    /// <summary>Имя класса.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Оборачиваемая структура. null означает пустое тело.</summary>
    public IStructure? Data { get; init; }
}
