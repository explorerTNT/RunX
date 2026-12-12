namespace RunX.Protocol.Domain;

/// <summary>
/// Режим сообщения RMC: запрос или ответ.
/// </summary>
public enum RmcMode
{
    /// <summary>Запрос.</summary>
    Request = 0,

    /// <summary>Ответ.</summary>
    Response = 1,
}
