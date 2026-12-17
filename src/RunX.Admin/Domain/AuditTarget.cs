namespace RunX.Admin.Domain;

/// <summary>
/// Тип объекта, над которым выполнено действие администратора. Технические имена,
/// русские подписи к ним даёт <see cref="AdminActions"/>.
/// </summary>
public static class AuditTarget
{
    /// <summary>Вход администратора.</summary>
    public const string Admin = "admin";

    /// <summary>Аккаунт RunX.</summary>
    public const string Account = "account";

    /// <summary>Устройство.</summary>
    public const string Device = "device";

    /// <summary>Сессия.</summary>
    public const string Session = "session";

    /// <summary>Билет.</summary>
    public const string Ticket = "ticket";

    /// <summary>Игровая комната.</summary>
    public const string Room = "room";

    /// <summary>Консоль: привязка аккаунта RunX.</summary>
    public const string Console = "console";
}
