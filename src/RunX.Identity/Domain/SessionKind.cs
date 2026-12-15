namespace RunX.Identity.Domain;

/// <summary>Вид сессии: чем подтвердил себя клиент при входе.</summary>
public enum SessionKind
{
    /// <summary>Вход по нику и паролю.</summary>
    User = 0,

    /// <summary>Вход по подписи ключом устройства.</summary>
    Device = 1,
}
