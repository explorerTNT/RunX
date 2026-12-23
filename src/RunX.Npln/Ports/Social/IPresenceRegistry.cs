using Nn.Npln.Common;

namespace RunX.Npln.Ports;

/// <summary>Кто в сети и что игроки опубликовали о себе. Игрок в сети, пока открыт его поток KeepAlive.</summary>
public interface IPresenceRegistry
{
    /// <summary>Отмечает игрока вошедшим. Освобождение возвращённой ссылки снимает присутствие.</summary>
    IDisposable Enter(string userName);

    /// <summary>Вливает частичное обновление в атрибуты, которые уже известны об игроке. Игрок не в сети: обновление негде хранить.</summary>
    void Publish(string userName, IEnumerable<KeyValuePair<string, Value>> attributes);

    /// <summary>Атрибуты игрока в сети или null, если игрок не в сети. Возвращается копия.</summary>
    IReadOnlyDictionary<string, Value>? Lookup(string userName);

    /// <summary>Сигнал на любое изменение присутствия. Освобождение снимает подписку.</summary>
    INplnChangeSignal Watch();
}
