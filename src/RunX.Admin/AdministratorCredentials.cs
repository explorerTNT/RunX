namespace RunX.Admin;

/// <summary>
/// Учётная запись администратора панели. Пароль хранится только в виде хеша PBKDF2,
/// открытый пароль в конфигурации не встречается.
/// </summary>
public sealed record AdministratorCredentials
{
    /// <summary>Имя для входа, уникально среди администраторов.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Закодированный хеш пароля в формате <c>pbkdf2-sha256$итерации$соль$хеш</c>.</summary>
    public string PasswordHash { get; init; } = string.Empty;
}
