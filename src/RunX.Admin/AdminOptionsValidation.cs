using RunX.Admin.Ports;

namespace RunX.Admin;

/// <summary>
/// Проверка настроек панели при запуске: ошибки конфигурации останавливают хост сразу,
/// а не превращаются в загадочный отказ входа. Возвращает нормализованные настройки
/// (имена администраторов без крайних пробелов).
/// </summary>
public static class AdminOptionsValidation
{
    private static readonly TimeSpan MinSessionLifetime = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxSessionLifetime = TimeSpan.FromDays(7);

    /// <summary>Проверяет настройки и возвращает копию с нормализованными именами администраторов.</summary>
    /// <exception cref="InvalidOperationException">Настройка вышла за допустимые пределы.</exception>
    public static AdminOptions NormalizeAndValidate(AdminOptions options, IPasswordHasher hasher)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(hasher);

        if (options.SessionLifetime < MinSessionLifetime || options.SessionLifetime > MaxSessionLifetime)
        {
            throw new InvalidOperationException(
                "Admin:SessionLifetime должен быть от 1 минуты до 7 суток, например 08:00:00.");
        }

        if (options.LoginRequestsPerMinute < 1 || options.PageRequestsPerMinute < 1)
        {
            throw new InvalidOperationException("Admin:LoginRequestsPerMinute и Admin:PageRequestsPerMinute должны быть не меньше единицы.");
        }

        ArgumentNullException.ThrowIfNull(options.Administrators);

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var administrators = new AdministratorCredentials[options.Administrators.Length];
        for (var index = 0; index < options.Administrators.Length; index++)
        {
            var administrator = options.Administrators[index] ?? throw Invalid(index, "запись пуста.");
            var name = administrator.Name?.Trim() ?? string.Empty;

            if (name.Length == 0 || name.Length > AdminAuthentication.MaxNameLength)
            {
                throw Invalid(index, "Name не задан или длиннее 100 символов.");
            }

            if (!names.Add(name))
            {
                throw Invalid(index, "имя администратора повторяется.");
            }

            if (!hasher.IsValid(administrator.PasswordHash))
            {
                throw Invalid(index, "PasswordHash не распознан как pbkdf2-sha256 с числом итераций не ниже 210000 (новые хеши создаются с 600000). Создайте хеш командой hash-password.");
            }

            administrators[index] = administrator with { Name = name };
        }

        return options with { Administrators = administrators };
    }

    private static InvalidOperationException Invalid(int index, string reason) =>
        new($"Admin:Administrators:{index}: {reason}");
}
