using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Общие собственные тестовые данные и помощники. Все значения синтетические и подобраны вручную:
/// захваченный трафик, ключи и данные реальных игр не используются.
/// Тесты работают с библиотекой так же, как её потребитель: через интерфейсы портов,
/// полученные из фабрики <see cref="ProtocolModule"/>.
/// </summary>
internal static class TestSupport
{
    /// <summary>Синтетический ключ доступа, придуманный только для тестов.</summary>
    public const string AccessKey = "runx-test-access-key";

    /// <summary>Второй синтетический ключ доступа, отличающийся от первого.</summary>
    public const string OtherAccessKey = "another-test-key";

    /// <summary>Профиль Switch для NEX 4.0.0: заголовки структур включены, PID размером 8 байт.</summary>
    public static NexSettings SwitchSettings { get; } = NexSettings.CreateSwitchProfile(AccessKey, 40000);

    /// <summary>Сервисы по умолчанию для профиля Switch, собранные фабрикой.</summary>
    public static ProtocolServices Services { get; } = ProtocolModule.CreateServices(SwitchSettings);

    /// <summary>Создаёт профиль без заголовков структур с заданным размером PID.</summary>
    public static NexSettings CreateFlatSettings(int pidSize)
    {
        return new NexSettings
        {
            NexVersion = 30500,
            StructHeader = false,
            PidSize = pidSize,
        };
    }

    /// <summary>Собирает сервисы по умолчанию для заданных настроек. Без аргумента берётся профиль Switch.</summary>
    public static ProtocolServices CreateServices(NexSettings? settings = null)
    {
        var effective = settings ?? SwitchSettings;
        return ProtocolModule.CreateServices(effective);
    }

    /// <summary>Создаёт писатель через порт для заданных настроек. Без аргумента берётся профиль Switch.</summary>
    public static IStreamWriter CreateWriter(NexSettings? settings = null)
    {
        var services = CreateServices(settings);
        return services.Streams.CreateWriter(services.Settings);
    }

    /// <summary>Записывает значения через делегат и возвращает читатель над записанными байтами.</summary>
    public static IStreamReader WriteThenRead(Action<IStreamWriter> write, NexSettings? settings = null)
    {
        // Читатель создаётся строго после записи: представление Bytes снимается с текущего буфера.
        var writer = CreateWriter(settings);
        write(writer);
        return CreateServices(settings).Streams.CreateReader(writer.Bytes, writer.Settings);
    }

    /// <summary>Создаёт читатель профиля Switch над заданными байтами.</summary>
    public static IStreamReader CreateReader(params byte[] data) => Services.Streams.CreateReader(data, SwitchSettings);

    /// <summary>Создаёт читатель профиля Switch над заданными байтами.</summary>
    public static IStreamReader CreateReader(ReadOnlyMemory<byte> data) => Services.Streams.CreateReader(data, SwitchSettings);

    /// <summary>Собирает байты в массив: удобная запись ожидаемых последовательностей.</summary>
    public static byte[] Bytes(params byte[] bytes) => bytes;

    /// <summary>Проверяет, что поток прочитан до конца без ошибок.</summary>
    public static void AssertConsumed(IStreamReader reader)
    {
        Assert.False(reader.HasError);
        Assert.Equal(0, reader.Remaining);
    }
}
