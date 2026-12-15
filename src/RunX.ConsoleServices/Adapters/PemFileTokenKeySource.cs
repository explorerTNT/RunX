using System.Security.Cryptography;
using System.Text;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Ключ подписи токенов в PEM-файле: закрытый ключ RSA (PKCS#1 или PKCS#8). Если файла нет,
/// ключ RSA 2048 создаётся и сохраняется в тот же каталог. Новый файл сначала пишется во
/// временный файл, доступный только владельцу процесса, и затем переименовывается, поэтому
/// после сбоя не остаётся половины ключа.
/// </summary>
public sealed class PemFileTokenKeySource : ITokenKeySource
{
    /// <summary>Размер ключа в битах: минимальный для нового и для прочитанного ключа.</summary>
    public const int KeySize = 2048;

    private static readonly byte[] SignatureProbe = [0x52, 0x75, 0x6E, 0x58];

    /// <summary>Создаёт источник ключа по пути к PEM-файлу.</summary>
    public PemFileTokenKeySource(string keyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyPath);
        KeyPath = keyPath;
    }

    /// <summary>Путь к PEM-файлу.</summary>
    public string KeyPath { get; }

    /// <inheritdoc />
    public bool CreatedNewKey { get; private set; }

    /// <inheritdoc />
    public ITokenSigner GetSigner()
    {
        CreatedNewKey = !File.Exists(KeyPath);
        return new RsaTokenSigner(CreatedNewKey ? CreateAndSave() : Load());
    }

    private RSA CreateAndSave()
    {
        var rsa = RSA.Create(KeySize);
        try
        {
            var directory = Path.GetDirectoryName(KeyPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temporary = KeyPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            WritePrivateFile(temporary, rsa.ExportPkcs8PrivateKeyPem());
            try
            {
                File.Move(temporary, KeyPath);
            }
            catch (IOException) when (File.Exists(KeyPath))
            {
                // Другой процесс создал файл на мгновение раньше: берём его ключ, свой убираем.
                File.Delete(temporary);
                CreatedNewKey = false;
                rsa.Dispose();
                return Load();
            }

            return rsa;
        }
        catch
        {
            rsa.Dispose();
            throw;
        }
    }

    private RSA Load()
    {
        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(File.ReadAllText(KeyPath));

            // Пробная подпись: файл с одним открытым ключом или ключ, непригодный для подписи,
            // останавливает запуск, а не первый запрос токена.
            _ = rsa.SignData(SignatureProbe, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException or IOException)
        {
            rsa.Dispose();
            throw new InvalidOperationException(
                $"Ключ подписи токенов не прочитан из файла {KeyPath}: файл повреждён, недоступен или не содержит закрытого ключа RSA.",
                exception);
        }

        if (rsa.KeySize < KeySize)
        {
            rsa.Dispose();
            throw new InvalidOperationException($"Ключ подписи токенов в файле {KeyPath} короче {KeySize} бит.");
        }

        return rsa;
    }

    private static void WritePrivateFile(string path, string content)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            // Закрытый ключ читает и пишет только владелец процесса.
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using var stream = new FileStream(path, options);
        stream.Write(Encoding.UTF8.GetBytes(content));
        stream.Flush(flushToDisk: true);
    }
}
