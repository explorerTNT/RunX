using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Готовый набор для проверок вызова dauth: хранилище, которое ничего не удаляет,
/// управляемые часы, детерминированный генератор и сервис, собранный на них.
/// </summary>
internal sealed class ConsoleServicesChallengeContext
{
    /// <summary>Часы.</summary>
    public ManualTimeProvider Clock { get; } = new();

    /// <summary>Генератор.</summary>
    public SequentialConsoleRandom Random { get; } = new();

    /// <summary>Хранилище вызовов.</summary>
    public RecordingChallengeStore Store { get; } = new();

    /// <summary>Сценарий вызова dauth.</summary>
    public DauthChallengeService Service { get; }

    /// <summary>Создаёт набор.</summary>
    public ConsoleServicesChallengeContext()
    {
        Service = new DauthChallengeService(Store, Random, Clock);
    }
}
