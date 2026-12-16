using System.Buffers.Text;
using System.Text;
using RunX.Identity.Adapters;
using RunX.Identity.Domain;
using static RunX.SecurityTests.IdentitySecurityTestSupport;

namespace RunX.SecurityTests;

/// <summary>
/// Хеш пароля: строка хеша не содержит пароля, соли двух хешей одного пароля различны,
/// проверка отвергает неверный пароль и любой искажённый хеш, параметры по умолчанию
/// соответствуют проектному документу.
/// </summary>
public class IdentityPasswordHashSecurityTests
{
    private const int FastIterations = IdentityOptions.MinPasswordIterations;

    [Fact]
    public async Task HashString_DoesNotContainPassword()
    {
        var hasher = new Pbkdf2PasswordHasher(FastOptions);

        var hash = await hasher.HashAsync(Password, CancellationToken.None);

        var text = hash.ToPhcString();
        Assert.DoesNotContain(Password, text, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, hash.ToString(), StringComparison.Ordinal);
        var encoded = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(Password));
        Assert.DoesNotContain(encoded, text, StringComparison.Ordinal);
        Assert.DoesNotContain(encoded[..20], text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TwoHashesOfSamePassword_HaveDifferentSaltsAndOutputs()
    {
        // Параметры по умолчанию: одна пара хешей с 600 000 итераций.
        var hasher = new Pbkdf2PasswordHasher();

        var first = await hasher.HashAsync(Password, CancellationToken.None);
        var second = await hasher.HashAsync(Password, CancellationToken.None);

        Assert.NotEqual(first.Salt.ToArray(), second.Salt.ToArray());
        Assert.NotEqual(first.Hash.ToArray(), second.Hash.ToArray());
        Assert.NotEqual(first.ToPhcString(), second.ToPhcString());
        Assert.Equal(600_000, first.Iterations);
        Assert.Equal(16, first.Salt.Length);
        Assert.Equal(32, first.Hash.Length);
        Assert.StartsWith("$pbkdf2-sha256$i=600000$", first.ToPhcString());
        Assert.True(await hasher.VerifyAsync(Password, first, CancellationToken.None));
        Assert.True(await hasher.VerifyAsync(Password, second, CancellationToken.None));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("correct-horse-batterY")]
    [InlineData("correct-horse-battery ")]
    [InlineData(" correct-horse-battery")]
    [InlineData("correct-horse-batter")]
    [InlineData("correct-horse-batterz")]
    [InlineData("another-passphrase-9")]
    public async Task Verify_RejectsWrongPassword(string candidate)
    {
        var hasher = new Pbkdf2PasswordHasher(FastOptions);
        var hash = await hasher.HashAsync(Password, CancellationToken.None);

        Assert.False(await hasher.VerifyAsync(candidate, hash, CancellationToken.None));
    }

    [Fact]
    public async Task Verify_RejectsVeryLongWrongPassword()
    {
        var hasher = new Pbkdf2PasswordHasher(FastOptions);
        var hash = await hasher.HashAsync(Password, CancellationToken.None);

        Assert.False(await hasher.VerifyAsync(Password + new string('x', 10_000), hash, CancellationToken.None));
    }

    [Fact]
    public async Task LongPassword_IsHashedAndVerified()
    {
        var hasher = new Pbkdf2PasswordHasher(FastOptions);
        var password = new string('p', 127) + "Q";

        var hash = await hasher.HashAsync(password, CancellationToken.None);

        Assert.Equal(128, Encoding.UTF8.GetByteCount(password));
        Assert.True(await hasher.VerifyAsync(password, hash, CancellationToken.None));
        Assert.False(await hasher.VerifyAsync(password[..^1], hash, CancellationToken.None));
    }

    [Fact]
    public async Task Verify_RejectsHashShorterThanConfiguredKey()
    {
        var hasher = new Pbkdf2PasswordHasher(FastOptions);
        var hash = await hasher.HashAsync(Password, CancellationToken.None);

        // Ключ обрезан на один байт и заново закодирован: запись корректна, но ключ короче настроенной длины.
        // Раньше такой хеш проходил проверку: ключ выводился ровно длины хеша и совпадал с обрезанным.
        var parts = hash.ToPhcString().Split('$');
        parts[4] = Base64Url.EncodeToString(hash.Hash.Span[..^1]);
        var truncated = PasswordHash.Parse(string.Join('$', parts));

        Assert.False(await hasher.VerifyAsync(Password, truncated, CancellationToken.None));
    }

    [Fact]
    public async Task Verify_RejectsCorruptedHashWithoutThrowing()
    {
        var hasher = new Pbkdf2PasswordHasher(FastOptions);
        var hash = await hasher.HashAsync(Password, CancellationToken.None);
        var parts = hash.ToPhcString().Split('$');
        var corrupted = new[]
        {
            Replace(parts, 4, Flip(parts[4])),                    // искажён хеш
            Replace(parts, 3, Flip(parts[3])),                    // искажена соль
            Replace(parts, 2, "i=" + (FastIterations + 1)),       // искажено число итераций
            Replace(parts, 2, "i=0"),                              // нулевые итерации
            Replace(parts, 2, "i=99999999999"),                    // число вне int
            Replace(parts, 4, parts[4][..^1]),                    // хеш обрезан
            Replace(parts, 4, string.Empty),                       // хеш стёрт
            Replace(parts, 3, string.Empty),                       // соль стёрта
            Replace(parts, 1, "pbkdf2-sha512"),                   // чужой алгоритм
            Replace(parts, 0, "x"),                                // мусор перед первым знаком $
            hash.ToPhcString() + "x",                              // лишний символ в конце
            hash.ToPhcString()[1..],                               // срезан первый знак $
            "$pbkdf2-sha256$i=" + FastIterations + "$" + Flip(parts[3]) + "$" + Flip(parts[4]),  // искажены соль и хеш сразу
        };

        foreach (var value in corrupted)
        {
            var parsed = PasswordHash.TryParse(value, out var corruptedHash);

            // Искажённая строка либо не разбирается вовсе, либо не проходит проверку пароля.
            if (parsed)
            {
                Assert.False(await hasher.VerifyAsync(Password, corruptedHash!, CancellationToken.None), value);
            }
            else
            {
                Assert.Throws<FormatException>(() => PasswordHash.Parse(value));
            }
        }

        // Подлинный хеш по-прежнему проходит.
        Assert.True(await hasher.VerifyAsync(Password, hash, CancellationToken.None));
    }

    [Fact]
    public async Task Hash_FromOneInstance_VerifiesUnderAnotherInstance()
    {
        // Соли случайны для каждого хеша, общего секретного ключа нет: независимые экземпляры совместимы.
        var hash = await new Pbkdf2PasswordHasher(FastOptions).HashAsync(Password, CancellationToken.None);

        Assert.True(await new Pbkdf2PasswordHasher(FastOptions).VerifyAsync(Password, hash, CancellationToken.None));
    }

    [Fact]
    public async Task Verify_IsRejectedForHashWithUnreasonableIterations()
    {
        // Защита от зависания на испорченной записи: слишком большое число итераций не выполняется.
        var hasher = new Pbkdf2PasswordHasher(FastOptions);
        var hash = PasswordHash.Parse($"$pbkdf2-sha256$i={IdentityOptions.MaxPasswordIterations + 1}$c2FsdA$aGFzaA");

        Assert.False(await hasher.VerifyAsync(Password, hash, CancellationToken.None));
    }

    private static string Replace(string[] parts, int index, string value) =>
        string.Join('$', parts.Select((part, position) => position == index ? value : part));

    // Меняет последний символ на соседний в алфавите base64url, сохраняя каноническую запись.
    // Первый символ меняется всегда: у него шесть значимых бит, поэтому байты меняются при любой длине.
    // Последний символ не годится: в нём может быть только два значимых бита, и замена ничего не меняет.
    private static string Flip(string value) => (value[0] == 'A' ? "B" : "A") + value[1..];
}
