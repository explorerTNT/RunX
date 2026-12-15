namespace RunX.Admin.Domain;

/// <summary>Исход команды администратора.</summary>
public enum CommandStatus
{
    /// <summary>Действие выполнено и записано в аудит.</summary>
    Applied = 0,

    /// <summary>Объект не найден.</summary>
    NotFound = 1,

    /// <summary>Объект уже находится в нужном состоянии или запрос некорректен.</summary>
    InvalidState = 2,
}
