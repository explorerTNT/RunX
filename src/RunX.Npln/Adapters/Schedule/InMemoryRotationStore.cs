using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Ротация в памяти процесса на время проверки консоли.</summary>
public sealed class InMemoryRotationStore : IRotationStore
{
    private volatile Rotation? _current;

    public Rotation? Current => _current;

    public void Replace(Rotation rotation) => _current = rotation;
}
