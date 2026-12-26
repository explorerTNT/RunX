namespace RunX.Admin.Ports;

/// <summary>
/// Порт публичного статуса «кто онлайн» для страницы сайта: агрегаты аккаунтов, консолей, комнат
/// и заявок без идентификаторов, ников и адресов. Реализация кеширует результат, поэтому
/// данные пересчитываются не чаще заданного интервала.
/// </summary>
public interface IPublicStatus
{
    /// <summary>Возвращает свежий агрегат статуса.</summary>
    Task<PublicStatusResponse> GetAsync(CancellationToken cancellationToken);
}
