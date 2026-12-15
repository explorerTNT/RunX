using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Обёртка над хешировщиком: считает вызовы и запоминает хеши, с которыми работали,
/// чтобы проверять, что вход с неизвестным ником выполняет ту же работу с хешем
/// с теми же параметрами.
/// </summary>
internal sealed class CountingPasswordHasher : IPasswordHasher
{
    private readonly IPasswordHasher _inner;

    /// <summary>Создаёт обёртку над <paramref name="inner"/>.</summary>
    public CountingPasswordHasher(IPasswordHasher inner)
    {
        _inner = inner;
    }

    /// <summary>Число вызовов хеширования.</summary>
    public int HashCalls { get; set; }

    /// <summary>Число вызовов проверки.</summary>
    public int VerifyCalls { get; set; }

    /// <summary>Хеши, которые передавались в проверку, по порядку.</summary>
    public List<PasswordHash> VerifiedHashes { get; } = [];

    /// <inheritdoc />
    public async ValueTask<PasswordHash> HashAsync(string password, CancellationToken cancellationToken)
    {
        HashCalls++;
        return await _inner.HashAsync(password, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<bool> VerifyAsync(string password, PasswordHash hash, CancellationToken cancellationToken)
    {
        VerifyCalls++;
        VerifiedHashes.Add(hash);
        return await _inner.VerifyAsync(password, hash, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<bool> IsOutdatedAsync(PasswordHash hash, CancellationToken cancellationToken) =>
        _inner.IsOutdatedAsync(hash, cancellationToken);
}
