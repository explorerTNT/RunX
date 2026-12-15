using System.Globalization;
using RunX.Admin.Adapters.Security;
using RunX.Admin.Ports;

namespace RunX.Admin;

/// <summary>
/// Команда хоста <c>hash-password</c>: спрашивает пароль дважды без вывода на экран
/// (скрытый ввод обеспечивает хост) и печатает закодированный хеш для конфигурации.
/// Сам пароль нигде не печатается и не сохраняется.
/// </summary>
public static class AdminPasswordTool
{
    /// <summary>Имя команды.</summary>
    public const string CommandName = "hash-password";

    /// <summary>Минимальная длина пароля администратора.</summary>
    public const int MinPasswordLength = 12;

    /// <summary>Максимальная длина пароля администратора.</summary>
    public const int MaxPasswordLength = 256;

    private const string IterationsOption = "--iterations";

    /// <summary>Это аргумент команды генерации хеша.</summary>
    public static bool IsHashCommand(string argument) =>
        argument == CommandName || argument == "--" + CommandName;

    /// <summary>
    /// Выполняет команду. Возвращает код завершения: 0 успешно, 2 ошибка во вводе.
    /// Необязательный аргумент <c>--iterations N</c> задаёт число итераций не ниже минимума.
    /// </summary>
    public static int Run(string[] args, TextReader input, TextWriter output, IPasswordHasher defaultHasher)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(defaultHasher);

        if (!TryReadIterations(args, out var iterations, out var error))
        {
            output.WriteLine(error);
            return 2;
        }

        output.WriteLine("Генерация хеша пароля администратора RunX (PBKDF2-HMAC-SHA256, {0} итераций).", iterations);
        output.Write("Пароль: ");
        var password = input.ReadLine();
        output.Write("Повторите пароль: ");
        var confirmation = input.ReadLine();
        output.WriteLine();

        if (string.IsNullOrEmpty(password))
        {
            output.WriteLine("Ошибка: пароль не может быть пустым.");
            return 2;
        }

        if (password.Length is < MinPasswordLength or > MaxPasswordLength)
        {
            output.WriteLine("Ошибка: пароль должен быть длиной от {0} до {1} символов.", MinPasswordLength, MaxPasswordLength);
            return 2;
        }

        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            output.WriteLine("Ошибка: пароли не совпадают.");
            return 2;
        }

        var hasher = iterations == Pbkdf2PasswordHasher.DefaultIterations ? defaultHasher : new Pbkdf2PasswordHasher(iterations);
        var encoded = hasher.Hash(password);

        output.WriteLine("Хеш готов. Он не содержит пароля, но всё равно не коммитьте его в репозиторий:");
        output.WriteLine(encoded);
        output.WriteLine();
        output.WriteLine("Задайте администратора в переменных окружения хоста:");
        output.WriteLine("  Admin__Administrators__0__Name=<имя администратора>");
        output.WriteLine("  Admin__Administrators__0__PasswordHash={0}", encoded);
        return 0;
    }

    // Разбирает необязательное --iterations N; без него используется минимум проекта.
    private static bool TryReadIterations(string[] args, out int iterations, out string error)
    {
        iterations = Pbkdf2PasswordHasher.DefaultIterations;
        error = string.Empty;
        if (args.Length == 0)
        {
            return true;
        }

        if (args.Length != 2 || args[0] != IterationsOption
            || !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out iterations)
            || iterations is < Pbkdf2PasswordHasher.MinIterations or > Pbkdf2PasswordHasher.MaxIterations)
        {
            error = $"Ошибка: ожидается {CommandName} [{IterationsOption} N], где N от {Pbkdf2PasswordHasher.MinIterations} до {Pbkdf2PasswordHasher.MaxIterations}.";
            return false;
        }

        return true;
    }
}
