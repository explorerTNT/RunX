namespace RunX.Protocol.Domain;

/// <summary>
/// Одно сообщение Remote Method Call: запрос или ответ. Модель не знает о двоичном представлении:
/// кодирование и разбор выполняют адаптеры через порты <c>IRmcEncoder</c> и <c>IRmcDecoder</c>.
/// </summary>
public sealed class RmcMessage
{
    /// <summary>Номер метода ProcessNotificationEvent протокола уведомлений.</summary>
    public const uint NotificationMethod = 0x1;

    /// <summary>
    /// Начало диапазона номеров вызовов уведомлений: номер уведомления равен этому значению
    /// плюс счётчик, начиная с единицы.
    /// </summary>
    public const uint NotificationCallIdBase = 0xFFFE0000;

    /// <summary>Настройки, с которыми кодируется сообщение.</summary>
    public required NexSettings Settings { get; init; }

    /// <summary>Режим: запрос или ответ.</summary>
    public RmcMode Mode { get; init; }

    /// <summary>Номер протокола.</summary>
    public ushort Protocol { get; init; }

    /// <summary>Номер метода.</summary>
    public uint Method { get; init; }

    /// <summary>Номер вызова.</summary>
    public uint CallId { get; init; }

    /// <summary>Код результата (только для ответа с ошибкой). Всегда содержит бит ошибки.</summary>
    public uint Result { get; init; }

    /// <summary>Тело сообщения.</summary>
    public ReadOnlyMemory<byte> Body { get; init; }

    /// <summary>Признак того, что ответ содержит ошибку.</summary>
    public bool IsError { get; init; }

    /// <summary>Создаёт запрос.</summary>
    public static RmcMessage CreateRequest(
        NexSettings settings,
        ushort protocol,
        uint method,
        uint callId,
        ReadOnlyMemory<byte> body)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new RmcMessage
        {
            Settings = settings,
            Mode = RmcMode.Request,
            Protocol = protocol,
            Method = method,
            CallId = callId,
            Body = body,
        };
    }

    /// <summary>Создаёт успешный ответ.</summary>
    public static RmcMessage CreateSuccess(
        NexSettings settings,
        ushort protocol,
        uint method,
        uint callId,
        ReadOnlyMemory<byte> body)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new RmcMessage
        {
            Settings = settings,
            Mode = RmcMode.Response,
            Protocol = protocol,
            Method = method,
            CallId = callId,
            Body = body,
        };
    }

    /// <summary>Создаёт ответ с ошибкой. Бит ошибки устанавливается принудительно.</summary>
    public static RmcMessage CreateError(NexSettings settings, ushort protocol, uint callId, uint errorCode)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new RmcMessage
        {
            Settings = settings,
            Mode = RmcMode.Response,
            Protocol = protocol,
            CallId = callId,
            Result = errorCode | NexResult.ErrorMask,
            IsError = true,
        };
    }

    /// <summary>Создаёт ответ NotImplemented для метода, который сервер не обрабатывает.</summary>
    public static RmcMessage CreateNotImplemented(NexSettings settings, ushort protocol, uint callId)
    {
        return CreateError(settings, protocol, callId, ResultCodes.CoreNotImplemented);
    }

    /// <summary>
    /// Создаёт уведомление: оно оформлено как запрос на метод ProcessNotificationEvent
    /// протокола уведомлений и отправляется сервером клиенту.
    /// </summary>
    public static RmcMessage CreateNotification(NexSettings settings, uint callId, ReadOnlyMemory<byte> body)
    {
        return CreateRequest(settings, ProtocolIds.Notifications, NotificationMethod, callId, body);
    }
}
