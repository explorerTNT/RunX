using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт разрешения пользователя на точке выдачи билетов. Решает по имени пользователя и
/// дополнительным данным входа, пускать ли клиента и с каким PID и ключом шифровать его билет.
/// </summary>
/// <remarks>
/// Имя пользователя и дополнительные данные содержат учётные данные игрока: реализация
/// не записывает их в журнал. Исключение порта превращается в отказ с кодом
/// <see cref="ResultCodes.AuthUnknown"/> и в журнал попадает только его тип.
/// </remarks>
public interface ILoginAuthorizer
{
    /// <summary>Разрешает вход пользователя <paramref name="username"/> или отклоняет его.</summary>
    ValueTask<LoginAuthorization> AuthorizeAsync(
        string username,
        ReadOnlyMemory<byte> extraData,
        CancellationToken cancellationToken);
}
