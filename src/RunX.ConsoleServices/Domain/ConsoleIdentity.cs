namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Синтетические значения консоли в токенах. Настоящий сервер берёт их из запроса после
/// проверки MAC; RunX запрос не проверяет и идентификаторы консоли не собирает, поэтому
/// все консоли получают одни и те же значения.
/// </summary>
public static class ConsoleIdentity
{
    /// <summary>Субъект токена: слово RUNX в шестнадцатеричной записи и единица.</summary>
    public const string Subject = "52554e5800000001";

    /// <summary>Синтетический серийный номер консоли.</summary>
    public const string SerialNumber = "XAW1000000001";

    /// <summary>Код продукта консоли.</summary>
    public const string ProductCode = "HAC";

    /// <summary>Тип устройства.</summary>
    public const string DeviceType = "NX Prod 1";

    /// <summary>Идентификатор окружения в токене приложения.</summary>
    public const string EnvironmentId = "b46dba7094b16e11b9a0f3a1c3b76c63";

    /// <summary>Политика онлайн-игры: подписка не требуется.</summary>
    public const string FreePlayPolicy = "FREE";
}
