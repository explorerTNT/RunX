namespace RunX.Admin;

/// <summary>
/// Тело <c>POST /runx/public/register</c>: ник, пароль и адрес электронной почты. Пароль
/// в журнал не пишется; поле email обязательно, поэтому <see cref="Email"/> null или пустая
/// строка означает отказ.
/// </summary>
/// <param name="Nickname">Ник аккаунта RunX.</param>
/// <param name="Password">Пароль. В журнал не записывать.</param>
/// <param name="Email">Адрес электронной почты. В журнал не записывать.</param>
public sealed record PublicRegisterRequest(string? Nickname, string? Password, string? Email);
