using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.SecurityTests;

/// <summary>Обёртка над хешировщиком: считает проверки и запоминает хеши, с которыми работали.</summary>
internal sealed class IdentityCountingHasher : IPasswordHasher
{
    private readonly IPasswordHasher _inner;

    /// <summary>Создаёт обёртку над <paramref name="inner"/>.</summary>
    public IdentityCountingHasher(IPasswordHasher inner)
    {
        _inner = inner;
    }

    /// <summary>Число вызовов проверки.</summary>
    public int VerifyCalls { get; set; }

    /// <summary>Хеши, которые передавались в проверку.</summary>
    public List<PasswordHash> VerifiedHashes { get; } = [];

    /// <inheritdoc />
    public ValueTask<PasswordHash> HashAsync(string password, CancellationToken cancellationToken) =>
        _inner.HashAsync(password, cancellationToken);

    /// <inheritdoc />
    public ValueTask<bool> VerifyAsync(string password, PasswordHash hash, CancellationToken cancellationToken)
    {
        VerifyCalls++;
        VerifiedHashes.Add(hash);
        return _inner.VerifyAsync(password, hash, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<bool> IsOutdatedAsync(PasswordHash hash, CancellationToken cancellationToken) =>
        _inner.IsOutdatedAsync(hash, cancellationToken);
}
