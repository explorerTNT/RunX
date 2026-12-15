namespace RunX.Identity.Domain;

/// <summary>Состояние аккаунта.</summary>
public enum AccountStatus
{
    /// <summary>Активен: вход разрешён, сессии действительны.</summary>
    Active = 0,

    /// <summary>Отключён: вход запрещён, все сессии отозваны. Может быть включён снова.</summary>
    Disabled = 1,

    /// <summary>Удалён: вход запрещён, все сессии отозваны, учётные данные стёрты. Состояние окончательное.</summary>
    Deleted = 2,
}
