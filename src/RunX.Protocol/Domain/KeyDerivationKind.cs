namespace RunX.Protocol.Domain;

/// <summary>
/// Способ деривации ключа Kerberos из пароля и PID.
/// </summary>
public enum KeyDerivationKind
{
    /// <summary>
    /// Старый способ: md5(пароль) повторяется (65000 + pid % 1024) раз.
    /// </summary>
    Old = 0,

    /// <summary>
    /// Новый способ: md5(пароль) один раз, затем дописывается pid как u64 little-endian и снова md5.
    /// </summary>
    New = 1,
}
