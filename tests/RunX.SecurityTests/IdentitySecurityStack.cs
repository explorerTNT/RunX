using RunX.Identity;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.SecurityTests;

/// <summary>
/// Готовый набор для проверки безопасности Identity: сервисы, хранилище, часы, аудит,
/// считающий хешировщик и настройки, с которыми набор собран.
/// </summary>
internal sealed record IdentitySecurityStack(
    IdentityServices Services,
    IdentityMemoryStore Store,
    IdentityManualClock Clock,
    IdentityRecordingAudit Audit,
    IdentityCountingHasher Hasher,
    IdentityOptions Options);
