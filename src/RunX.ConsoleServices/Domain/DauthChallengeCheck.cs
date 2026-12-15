namespace RunX.ConsoleServices.Domain;

/// <summary>Результат проверки вызова dauth, присланного в запросе токена.</summary>
public enum DauthChallengeCheck
{
    /// <summary>Вызов выдан этим сервером и его срок не истёк.</summary>
    Valid = 0,

    /// <summary>Значение не является кодировкой base64url.</summary>
    Malformed = 1,

    /// <summary>Такой вызов не выдавался или уже удалён.</summary>
    Unknown = 2,

    /// <summary>Срок вызова истёк.</summary>
    Expired = 3,
}
