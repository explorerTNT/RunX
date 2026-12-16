namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Созданный пользователь консоли с первым аккаунтом устройства. Пароль аккаунта
/// устройства показывается консоли один раз, в этом ответе.
/// </summary>
/// <param name="User">Пользователь.</param>
/// <param name="DeviceAccountId">Идентификатор аккаунта устройства.</param>
/// <param name="DevicePassword">Пароль аккаунта устройства: только для ответа консоли.</param>
public sealed record BaasCreatedUser(BaasUser User, string DeviceAccountId, string DevicePassword)
{
    /// <summary>Не выводит пароль.</summary>
    public override string ToString() => $"BaasCreatedUser {{ DeviceAccountId = ***, DevicePassword = *** }}";
}
