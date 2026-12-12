namespace RunX.Protocol.Ports;

/// <summary>
/// Решение о входе: разрешён ли пользователь, его PID и ключ, которым шифруется билет клиента.
/// </summary>
/// <remarks>
/// Ключ источника возвращается клиенту вместе с билетом, поэтому клиент расшифровывает билет
/// без общего с сервером пароля. Ключ является секретом до отправки клиенту: в журнал не записывать.
/// </remarks>
public sealed class LoginAuthorization
{
    private LoginAuthorization(bool isAllowed, ulong pid, ReadOnlyMemory<byte> sourceKey)
    {
        IsAllowed = isAllowed;
        Pid = pid;
        SourceKey = sourceKey;
    }

    /// <summary>Разрешает вход пользователя <paramref name="pid"/> с ключом шифрования билета.</summary>
    public static LoginAuthorization Allow(ulong pid, ReadOnlyMemory<byte> sourceKey) => new(true, pid, sourceKey);

    /// <summary>Отклоняет вход.</summary>
    public static LoginAuthorization Deny() => new(false, 0, ReadOnlyMemory<byte>.Empty);

    /// <summary>Вход разрешён.</summary>
    public bool IsAllowed { get; }

    /// <summary>PID пользователя. Имеет смысл только при разрешённом входе.</summary>
    public ulong Pid { get; }

    /// <summary>Ключ шифрования билета клиента. Имеет смысл только при разрешённом входе.</summary>
    public ReadOnlyMemory<byte> SourceKey { get; }
}
