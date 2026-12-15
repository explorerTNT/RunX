using System.Net;
using System.Security.Claims;

namespace RunX.Admin.Domain;

/// <summary>
/// Администратор, от имени которого выполняется действие: имя и минимизированный IP-адрес.
/// Они попадают в запись аудита.
/// </summary>
/// <param name="Name">Имя администратора из конфигурации.</param>
/// <param name="IpPrefix">Минимизированный IP-адрес, с которого пришёл запрос.</param>
public sealed record AdminActor(string Name, string IpPrefix)
{
    /// <summary>
    /// Собирает исполнителя из проверенного принципала и удалённого адреса. Адрес
    /// минимизируется сразу, полное значение дальше не передаётся.
    /// </summary>
    public static AdminActor FromPrincipal(ClaimsPrincipal principal, IPAddress? remoteAddress)
    {
        ArgumentNullException.ThrowIfNull(principal);

        var name = principal.Identity?.Name;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("У принципала нет имени, действие администратора невозможно записать в аудит.");
        }

        return new AdminActor(name, IpMinimizer.Minimize(remoteAddress));
    }
}
