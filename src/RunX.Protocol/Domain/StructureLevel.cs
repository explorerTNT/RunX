using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Один уровень иерархии классов в <see cref="IStructure"/>.
/// </summary>
public sealed class StructureLevel
{
    /// <summary>Версия уровня. Попадает в заголовок, когда заголовки структур включены.</summary>
    public byte Version { get; init; }

    /// <summary>Записывает собственные поля уровня. null означает пустое тело уровня.</summary>
    public Action<IStreamWriter>? Save { get; init; }

    /// <summary>Читает собственные поля уровня. null означает, что тело уровня пропускается.</summary>
    public Action<IStreamReader>? Load { get; init; }
}
