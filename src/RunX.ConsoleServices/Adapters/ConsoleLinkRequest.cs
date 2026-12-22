namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Запрос привязки от домашней программы RunX Link: вид (<c>login</c> или <c>register</c>)
/// и учётные данные, введённые на консоли.
/// </summary>
public sealed record ConsoleLinkRequest(string? Intent, string? Nickname, string? Password, string? PasswordRepeat);
