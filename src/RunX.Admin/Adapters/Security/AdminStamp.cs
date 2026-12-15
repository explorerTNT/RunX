using System.Security.Cryptography;
using System.Text;

namespace RunX.Admin.Adapters.Security;

/// <summary>
/// Отпечаток учётной записи администратора: меняется, когда меняется хеш пароля. Кладётся
/// в cookie и проверяется при каждом запросе, поэтому смена пароля администратора завершает
/// все его ранние входы. От отпечатка нельзя восстановить ни хеш, ни пароль.
/// </summary>
public static class AdminStamp
{
    /// <summary>Вычисляет отпечаток по имени администратора и его закодированному хешу.</summary>
    public static string Compute(string name, string passwordHash)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(passwordHash);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(name + "\n" + passwordHash));
        return Convert.ToBase64String(bytes);
    }
}
