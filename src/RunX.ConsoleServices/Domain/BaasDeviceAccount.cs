namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Аккаунт устройства: учётная запись консоли в BaaS. Выдаётся сервером при создании
/// пользователя, консоль хранит идентификатор и пароль и входит по ним при каждой загрузке.
/// На сервере остаётся хеш пароля и ссылка на пользователя, к которому аккаунт относится.
/// </summary>
public sealed record BaasDeviceAccount
{
    /// <summary>Создаёт аккаунт устройства.</summary>
    /// <param name="id">Идентификатор: 16 шестнадцатеричных цифр.</param>
    /// <param name="passwordHash">Хеш пароля из <see cref="BaasDevicePasswords.Hash"/>.</param>
    /// <param name="userId">Идентификатор пользователя консоли, к которому относится аккаунт.</param>
    /// <param name="createdAt">Время создания в UTC.</param>
    public BaasDeviceAccount(string id, string passwordHash, string userId, DateTimeOffset createdAt)
    {
        if (!ConsoleAccountIds.IsConsoleId(id))
        {
            throw new ArgumentException("Идентификатор аккаунта устройства состоит из 16 шестнадцатеричных цифр.", nameof(id));
        }

        if (!BaasDevicePasswords.IsHash(passwordHash))
        {
            throw new ArgumentException("Хеш пароля состоит из 64 шестнадцатеричных цифр.", nameof(passwordHash));
        }

        if (!ConsoleAccountIds.IsConsoleId(userId))
        {
            throw new ArgumentException("Идентификатор пользователя состоит из 16 шестнадцатеричных цифр.", nameof(userId));
        }

        Id = id;
        PasswordHash = passwordHash;
        UserId = userId;
        CreatedAt = createdAt;
    }

    /// <summary>Идентификатор аккаунта устройства: 16 шестнадцатеричных цифр.</summary>
    public string Id { get; }

    /// <summary>Хеш пароля. Сам пароль не хранится.</summary>
    public string PasswordHash { get; }

    /// <summary>Идентификатор пользователя консоли, к которому относится аккаунт.</summary>
    public string UserId { get; }

    /// <summary>Время создания в UTC.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Возвращает аккаунт, отнесённый к другому пользователю.</summary>
    public BaasDeviceAccount WithUser(string userId) => new(Id, PasswordHash, userId, CreatedAt);

    /// <summary>Не выводит идентификаторы и хеш пароля.</summary>
    public override string ToString() => $"BaasDeviceAccount {{ CreatedAt = {CreatedAt:O} }}";
}
