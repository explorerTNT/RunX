namespace RunX.Identity.Domain;

/// <summary>
/// Аккаунт RunX: идентификатор, ник, состояние, время создания и изменения, версия для
/// конкурентного контроля. Неизменяемый: смена состояния создаёт новую запись с версией
/// на единицу больше, и хранилище принимает её, только если сохранённая версия совпала.
/// </summary>
public sealed record Account
{
    /// <summary>Создаёт запись аккаунта.</summary>
    public Account(
        AccountId id,
        Nickname nickname,
        AccountStatus status,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        long version)
    {
        if (nickname.IsEmpty)
        {
            throw new ArgumentException("Ник аккаунта не задан.", nameof(nickname));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (version < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "Версия аккаунта начинается с единицы.");
        }

        Id = id;
        Nickname = nickname;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        Version = version;
    }

    /// <summary>Идентификатор аккаунта.</summary>
    public AccountId Id { get; }

    /// <summary>Ник.</summary>
    public Nickname Nickname { get; }

    /// <summary>Состояние.</summary>
    public AccountStatus Status { get; }

    /// <summary>Время создания в UTC.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Время последнего изменения в UTC.</summary>
    public DateTimeOffset UpdatedAt { get; }

    /// <summary>Версия для конкурентного контроля. Растёт на единицу с каждым изменением.</summary>
    public long Version { get; }

    /// <summary>Создаёт новый активный аккаунт с первой версией.</summary>
    public static Account Create(AccountId id, Nickname nickname, DateTimeOffset now) =>
        new(id, nickname, AccountStatus.Active, now, now, 1);

    /// <summary>Возвращает аккаунт в новом состоянии с версией на единицу больше.</summary>
    public Account WithStatus(AccountStatus status, DateTimeOffset now) =>
        new(Id, Nickname, status, CreatedAt, now, checked(Version + 1));

    /// <summary>Отмечает смену пароля: обновляется время изменения и версия.</summary>
    public Account WithPasswordChanged(DateTimeOffset now) =>
        new(Id, Nickname, Status, CreatedAt, now, checked(Version + 1));
}
