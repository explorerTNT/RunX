using System.Text;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Ответы Vermillion (службы устройства и аккаунта для игр): их игра спрашивает по JSON до всякого NPLN.
/// Формы сняты с настоящего сервера: игра разбирает ответ строго по ключам.
/// </summary>
public static class VermillionResponses
{
    private const string OnlineLicense = "{\"online_license\":{\"is_available\":true}}";

    /// <summary>Идентификатор устройства Vermillion: ключ в верблюжьем регистре, иначе игра его не видит.</summary>
    public static object DeviceId(string vermillionDeviceId) =>
        new Dictionary<string, string> { ["vermillionDeviceId"] = vermillionDeviceId };

    /// <summary>Настройка аккаунта с признаком действующей онлайн-лицензии: это пропуск в онлайн-режим.</summary>
    public static object AccountConfig() => Payload(OnlineLicense);

    /// <summary>Прочий раздел аккаунта: та же оболочка с пустым объектом внутри. Ответ 404 заставляет игру начинать настройку заново.</summary>
    public static object EmptyAccountSection() => Payload("{}");

    private static object Payload(string json) =>
        new Dictionary<string, string> { ["payload"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(json)) };
}
