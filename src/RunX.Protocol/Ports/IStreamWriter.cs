using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт записи потока NEX: значения записываются последовательно, кодирование зависит от настроек.
/// </summary>
/// <remarks>Не потокобезопасен: один писатель на один поток данных.</remarks>
public interface IStreamWriter
{
    /// <summary>Настройки, определяющие кодирование.</summary>
    NexSettings Settings { get; }

    /// <summary>
    /// Байты, записанные к текущему моменту. Представление ссылается на внутренний буфер писателя
    /// и меняется при следующей записи; независимая копия получается через <see cref="ToArray"/>.
    /// </summary>
    ReadOnlyMemory<byte> Bytes { get; }

    /// <summary>Возвращает копию байтов, записанных к текущему моменту.</summary>
    byte[] ToArray();

    /// <summary>Дописывает сырые байты.</summary>
    void Write(ReadOnlySpan<byte> data);

    /// <summary>Записывает целое без знака u8.</summary>
    void WriteU8(byte value);

    /// <summary>Записывает целое без знака u16.</summary>
    void WriteU16(ushort value);

    /// <summary>Записывает целое без знака u32.</summary>
    void WriteU32(uint value);

    /// <summary>Записывает целое без знака u64.</summary>
    void WriteU64(ulong value);

    /// <summary>Записывает целое со знаком s8 в дополнительном коде.</summary>
    void WriteS8(sbyte value);

    /// <summary>Записывает целое со знаком s16 в дополнительном коде.</summary>
    void WriteS16(short value);

    /// <summary>Записывает целое со знаком s32 в дополнительном коде.</summary>
    void WriteS32(int value);

    /// <summary>Записывает целое со знаком s64 в дополнительном коде.</summary>
    void WriteS64(long value);

    /// <summary>Записывает float побитово: битовое представление IEEE 754 как u32.</summary>
    void WriteFloat(float value);

    /// <summary>Записывает double побитово: битовое представление IEEE 754 как u64.</summary>
    void WriteDouble(double value);

    /// <summary>Записывает логическое значение: 1 для истины, 0 для лжи.</summary>
    void WriteBool(bool value);

    /// <summary>Записывает PID: 8 или 4 байта в зависимости от настроек.</summary>
    void WritePid(ulong value);

    /// <summary>
    /// Записывает строку NEX: длина в байтах UTF-8 как u16, включая завершающий нулевой байт,
    /// затем байты UTF-8 и 0x00.
    /// </summary>
    /// <exception cref="OverflowException">
    /// Строка вместе с завершающим нулём длиннее 65535 байт и не помещается в поле длины.
    /// </exception>
    void WriteString(string value);

    /// <summary>Записывает блоб байтов с префиксом длины u32.</summary>
    void WriteBuffer(ReadOnlySpan<byte> value);

    /// <summary>Записывает блоб байтов с префиксом длины u16.</summary>
    /// <exception cref="OverflowException">Блоб длиннее 65535 байт и не помещается в поле длины.</exception>
    void WriteQBuffer(ReadOnlySpan<byte> value);

    /// <summary>Записывает 32-битный код результата NEX.</summary>
    void WriteResult(uint code);

    /// <summary>Записывает упакованную отметку времени NEX (u64).</summary>
    void WriteDateTime(ulong value);

    /// <summary>Записывает упакованную отметку времени NEX (u64).</summary>
    void WriteDateTime(NexDateTime value);

    /// <summary>Записывает адрес станции как строку NEX.</summary>
    void WriteStationUrl(StationUrl url);

    /// <summary>
    /// Записывает структуру NEX. При включённых заголовках структур каждый уровень иерархии
    /// обрамляется как [u8 версия][u32 длина][тело].
    /// </summary>
    void WriteStructure(IStructure structure);

    /// <summary>
    /// Записывает список NEX List&lt;T&gt;: счётчик элементов u32, затем каждый элемент.
    /// </summary>
    void WriteList<T>(IReadOnlyCollection<T> list, Action<IStreamWriter, T> writeElement);

    /// <summary>
    /// Записывает словарь NEX Map&lt;K, V&gt;: счётчик пар u32, затем пары ключ-значение
    /// в порядке перечисления коллекции.
    /// </summary>
    /// <remarks>
    /// Для байт-в-байт стабильного вывода передавайте коллекцию с детерминированным порядком
    /// (например, отсортированную по ключу).
    /// </remarks>
    void WriteMap<TKey, TValue>(
        IReadOnlyDictionary<TKey, TValue> map,
        Action<IStreamWriter, TKey> writeKey,
        Action<IStreamWriter, TValue> writeValue)
        where TKey : notnull;

    /// <summary>Записывает значение с меткой типа. Неизвестная метка записывается без полезной нагрузки.</summary>
    void WriteVariant(Variant value);

    /// <summary>
    /// Записывает DataHolder («любые данные»): имя класса как строку NEX, затем u32, равный
    /// размеру следующего буфера вместе с его префиксом длины, затем тело как блоб с префиксом u32.
    /// Тело само является структурой в её рамке.
    /// </summary>
    void WriteAnyData(DataHolder holder);
}
