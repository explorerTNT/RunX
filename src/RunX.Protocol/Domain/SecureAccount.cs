/// <summary>
/// Учётная запись защищённой точки: её ключом шифруется билет сервера. Один и тот же PID
/// и пароль обязаны использовать и точка выдачи, и защищённая точка, иначе билет
/// не расшифруется. Значений по умолчанию нет: данные приходят из настроек.
/// </summary>
public sealed class SecureAccount
{
    /// <summary>Создаёт учётную запись защищённой точки.</summary>
    /// <exception cref="ArgumentException">Пароль пуст.</exception>
    public SecureAccount(ulong pid, string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        if (password.Length == 0)
        {
            throw new ArgumentException("Пароль защищённой точки не задан.", nameof(password));
        }

        Pid = pid;
        Password = password;
    }

    /// <summary>PID учётной записи.</summary>
    public ulong Pid { get; }

    /// <summary>Пароль. Секрет: в журнал не записывать.</summary>
    public string Password { get; }
}
