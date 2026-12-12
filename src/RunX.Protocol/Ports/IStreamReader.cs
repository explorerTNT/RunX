using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт чтения потока NEX. Отказоустойчивый дизайн: при обрыве (недостаточно байт)
/// первая ошибка запоминается в <see cref="Error"/>, дальнейшее чтение возвращает нули, поэтому
/// путь разбора может выполниться до конца и проверяется один раз в конце.
/// </summary>
/// <remarks>
/// Не потокобезопасен: один читатель на один поток данных.
/// Ошибка чтения во вложенном потоке (<see cref="ReadSubstream"/>) попадает во все родительские
/// потоки до корневого включительно, поэтому одной проверки корневого потока в конце достаточно,
/// чтобы увидеть порчу на любом уровне вложенности.
/// </remarks>
public interface IStreamReader
{
    /// <summary>Настройки, определяющие кодирование.</summary>
    NexSettings Settings { get; }

    /// <summary>Первая встреченная ошибка чтения или null, если ошибок не было.</summary>
    EndOfStreamException? Error { get; }

    /// <summary>Признак того, что чтение уже встретило ошибку.</summary>
    bool HasError { get; }

    /// <summary>Признак того, что курсор находится в конце данных или за ним.</summary>
    bool EndOfStream { get; }

    /// <summary>Число непрочитанных байт.</summary>
    int Remaining { get; }

    /// <summary>Возвращает все оставшиеся байты (пустой буфер в конце данных, без ошибки).</summary>
    ReadOnlyMemory<byte> ReadAll();

    /// <summary>
    /// Возвращает следующие <paramref name="count"/> байт либо пустой буфер при обрыве
    /// (с записью ошибки, если это первая ошибка).
    /// </summary>
    /// <remarks>
    /// Нулевая длина никогда не считается ошибкой, в том числе если ошибка уже встречалась.
    /// Отрицательная длина считается ошибкой.
    /// </remarks>
    ReadOnlyMemory<byte> ReadBytes(long count);

    /// <summary>Читает целое без знака u8.</summary>
    byte ReadU8();

    /// <summary>Читает целое без знака u16.</summary>
    ushort ReadU16();

    /// <summary>Читает целое без знака u32.</summary>
    uint ReadU32();

    /// <summary>Читает целое без знака u64.</summary>
    ulong ReadU64();

    /// <summary>Читает целое со знаком s8.</summary>
    sbyte ReadS8();

    /// <summary>Читает целое со знаком s16.</summary>
    short ReadS16();

    /// <summary>Читает целое со знаком s32.</summary>
    int ReadS32();

    /// <summary>Читает целое со знаком s64.</summary>
    long ReadS64();

    /// <summary>Читает float побитово: битовое представление IEEE 754 из u32.</summary>
    float ReadFloat();

    /// <summary>Читает double побитово: битовое представление IEEE 754 из u64.</summary>
    double ReadDouble();

    /// <summary>Читает логическое значение: любой ненулевой байт означает истину.</summary>
    bool ReadBool();

    /// <summary>Читает PID: 8 или 4 байта в зависимости от настроек.</summary>
    ulong ReadPid();

    /// <summary>
    /// Читает строку NEX и отбрасывает завершающий нулевой байт.
    /// Нулевая длина или обрыв дают пустую строку.
    /// </summary>
    string ReadString();

    /// <summary>Читает блоб байтов с префиксом длины u32.</summary>
    ReadOnlyMemory<byte> ReadBuffer();

    /// <summary>Читает блоб байтов с префиксом длины u16.</summary>
    ReadOnlyMemory<byte> ReadQBuffer();

    /// <summary>Читает 32-битный код результата NEX.</summary>
    uint ReadResult();

    /// <summary>Читает упакованную отметку времени NEX (u64).</summary>
    ulong ReadDateTime();

    /// <summary>Читает адрес станции из строки NEX.</summary>
    StationUrl ReadStationUrl();

    /// <summary>
    /// Читает блоб с префиксом u32 и возвращает вложенный поток чтения по его содержимому.
    /// </summary>
    /// <remarks>
    /// Ошибка чтения внутри вложенного потока попадает в родительский поток (и дальше до корня):
    /// после неё чтение родительского потока тоже возвращает нули. Курсор родительского потока
    /// при этом остаётся за блобом. Так порча внутри блоба не остаётся незамеченной, даже если
    /// вызывающий код прочитал вложенный поток не полностью.
    /// </remarks>
    IStreamReader ReadSubstream();

    /// <summary>
    /// Читает структуру. Байт версии каждого уровня читается и принимается как есть:
    /// версия выше ожидаемой допускается.
    /// </summary>
    void ReadStructure(IStructure structure);

    /// <summary>
    /// Читает список NEX List&lt;T&gt;. Счётчик элементов больше числа оставшихся байтов считается
    /// порчей (каждый элемент занимает в линии минимум один байт): записывается ошибка и возвращается пустой список.
    /// </summary>
    List<T> ReadList<T>(Func<IStreamReader, T> readElement);

    /// <summary>
    /// Читает словарь NEX Map&lt;K, V&gt;. Счётчик пар больше числа оставшихся байтов считается
    /// порчей: записывается ошибка и возвращается пустой словарь.
    /// </summary>
    Dictionary<TKey, TValue> ReadMap<TKey, TValue>(
        Func<IStreamReader, TKey> readKey,
        Func<IStreamReader, TValue> readValue)
        where TKey : notnull;

    /// <summary>Читает значение с меткой типа. Неизвестная метка читается без полезной нагрузки.</summary>
    Variant ReadVariant();

    /// <summary>
    /// Читает DataHolder («любые данные»): имя класса как строку NEX, поле размера u32 и тело
    /// как блоб с префиксом u32. Возвращает имя и тело без интерпретации: тип структуры по байтам
    /// не восстанавливается, тело разбирается вызывающим кодом.
    /// </summary>
    /// <remarks>
    /// Поле размера читается и не проверяется, как и байт версии структуры: оно служит
    /// для пропуска неизвестного содержимого и само по себе не подтверждает его формат.
    /// </remarks>
    (string Name, ReadOnlyMemory<byte> Body) ReadAnyData();
}
