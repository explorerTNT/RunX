using RunX.Identity;
using RunX.Identity.Adapters;
using RunX.Identity.Domain;

namespace RunX.SecurityTests;

/// <summary>
/// Общие данные и помощники проверок безопасности Identity. Все значения синтетические.
/// По умолчанию хеширование идёт с малым числом итераций, параметры по умолчанию
/// проверяются отдельно.
/// </summary>
internal static class IdentitySecurityTestSupport
{
    /// <summary>Синтетический пароль: 21 байт.</summary>
    public const string Password = "correct-horse-battery";

    /// <summary>Второй синтетический пароль.</summary>
    public const string OtherPassword = "another-passphrase-9";

    /// <summary>Быстрые настройки: минимально допустимое число итераций.</summary>
    public static IdentityOptions FastOptions { get; } = new() { PasswordIterations = IdentityOptions.MinPasswordIterations };

    /// <summary>Создаёт набор на хранилище в памяти. Без аргумента берутся быстрые настройки.</summary>
    public static IdentitySecurityStack Create(IdentityOptions? options = null)
    {
        var settings = options ?? FastOptions;
        var store = new IdentityMemoryStore();
        var clock = new IdentityManualClock();
        var audit = new IdentityRecordingAudit();
        var hasher = new IdentityCountingHasher(new Pbkdf2PasswordHasher(settings));
        var services = IdentityModule.CreateServices(
            new IdentityStores(store, store, store, store),
            settings,
            clock,
            audit,
            passwordHasher: hasher);
        return new IdentitySecurityStack(services, store, clock, audit, hasher, settings);
    }

    /// <summary>Регистрирует аккаунт и возвращает его.</summary>
    public static async Task<Account> RegisterAsync(IdentitySecurityStack stack, string nickname, string password = Password)
    {
        var result = await stack.Services.Registration.RegisterAsync(nickname, password, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Регистрация не прошла: {result.Error}.");
        return result.Value;
    }

    /// <summary>Выполняет вход и возвращает строку токена.</summary>
    public static async Task<string> SignInAsync(IdentitySecurityStack stack, string nickname, string password = Password)
    {
        var result = await stack.Services.SignIn.SignInAsync(nickname, password, CancellationToken.None);
        Assert.True(result.IsSuccess, $"Вход не прошёл: {result.Error}.");
        return result.Value.Session.Token.Value;
    }
}
