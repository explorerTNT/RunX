using RunX.Npln.Domain;

namespace RunX.Npln.Ports;

/// <summary>Текущая ротация расписаний: набор, который игра читает как одно целое.</summary>
public interface IRotationStore
{
    /// <summary>Построенная ротация или null, пока её нет.</summary>
    Rotation? Current { get; }

    /// <summary>Заменяет ротацию целиком: частичная замена оставила бы виды расписания на разных базах времени.</summary>
    void Replace(Rotation rotation);
}
