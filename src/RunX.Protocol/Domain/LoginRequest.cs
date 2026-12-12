using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Запрос входа на точке выдачи: имя пользователя и дополнительные данные. Дополнительные
/// данные точка выдачи не разбирает, а целиком передаёт в разрешение пользователя.
/// </summary>
/// <remarks>
/// Имя пользователя и дополнительные данные содержат учётные данные игрока: в журнал
/// они не записываются.
/// </remarks>
public sealed class LoginRequest
{
    private LoginRequest(string username, ReadOnlyMemory<byte> extraData)
    {
        Username = username;
        ExtraData = extraData;
    }

    /// <summary>Имя пользователя.</summary>
    public string Username { get; }

    /// <summary>Дополнительные данные входа: всё, что идёт в теле запроса после имени.</summary>
    public ReadOnlyMemory<byte> ExtraData { get; }

    /// <summary>
    /// Разбирает запрос Login и LoginEx: строка имени пользователя, за ней дополнительные
    /// данные до конца тела. null, если тело оборвано.
    /// </summary>
    public static LoginRequest? Read(IStreamReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var username = reader.ReadString();
        var extraData = reader.ReadAll();
        return reader.HasError ? null : new LoginRequest(username, extraData);
    }

    /// <summary>
    /// Разбирает запрос LoginWithContext: заголовок структуры (версия и длина содержимого),
    /// тип платформы (u32), строка имени пользователя, за ней дополнительные данные до конца
    /// тела. Заголовок читается и не проверяется. null, если тело оборвано.
    /// </summary>
    public static LoginRequest? ReadWithContext(IStreamReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        _ = reader.ReadU8();
        _ = reader.ReadU32();
        _ = reader.ReadU32();
        var username = reader.ReadString();
        var extraData = reader.ReadAll();
        return reader.HasError ? null : new LoginRequest(username, extraData);
    }
}
