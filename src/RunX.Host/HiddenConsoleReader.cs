using System.Text;

namespace RunX.Host;

/// <summary>
/// Чтение строки с консоли без эха: символы не печатаются, поэтому пароль не остаётся
/// на экране и в истории терминала. Если стандартный ввод перенаправлен (не терминал),
/// строка читается обычным образом, чтобы команду можно было использовать в сценариях.
/// Esc отменяет ввод и возвращает null.
/// </summary>
public sealed class HiddenConsoleReader : TextReader
{
    /// <inheritdoc />
    public override string? ReadLine()
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        var line = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return line.ToString();
            }

            if (key.Key == ConsoleKey.Escape)
            {
                Console.WriteLine();
                return null;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (line.Length > 0)
                {
                    line.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                line.Append(key.KeyChar);
            }
        }
    }
}
