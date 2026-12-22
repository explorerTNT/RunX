namespace RunX.ConsoleServices.Adapters;

/// <summary>Ответ домашней программе RunX Link: код привязки с ником аккаунта либо сообщение об ошибке.</summary>
public sealed record ConsoleLinkReply(string? Code, string? Nickname, string? Error);
