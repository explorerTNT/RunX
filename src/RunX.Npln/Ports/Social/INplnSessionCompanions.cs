namespace RunX.Npln.Ports;

/// <summary>Общая игровая сессия двух игроков: право отправить личное сообщение без дружбы.</summary>
public interface INplnSessionCompanions
{
    bool ShareSession(string firstUserName, string secondUserName);
}
