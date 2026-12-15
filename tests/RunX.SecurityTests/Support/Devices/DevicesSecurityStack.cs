using RunX.Devices;
using RunX.Identity;
using RunX.Identity.Ports;
using RunX.SecurityTests.Support.Devices;

namespace RunX.SecurityTests;

/// <summary>
/// Готовый набор для проверок безопасности Devices: сервисы Devices и Identity,
/// хранилища, часы и аудит обоих модулей.
/// </summary>
internal sealed record DevicesSecurityStack(
    IdentitySecurityStack Identity,
    DevicesServices Services,
    DevicesMemoryStore Store,
    DevicesRecordingAudit Audit,
    ISecretGenerator Secrets)
{
    /// <summary>Управляемые часы, общие для Identity и Devices.</summary>
    public IdentityManualClock Clock => Identity.Clock;

    /// <summary>Хранилище Identity: сессии и аккаунты.</summary>
    public IdentityMemoryStore IdentityStore => Identity.Store;
}
