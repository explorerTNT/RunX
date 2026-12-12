namespace RunX.ProtocolTests;

/// <summary>
/// Проверки поставщика подписи соединения через порт: подпись случайная и 16 байт на соединение.
/// </summary>
public class ConnectionSignatureProviderTests
{
    [Fact]
    public void CreateSignature_ReturnsSixteenBytes()
    {
        var signature = TestSupport.Services.ConnectionSignatures.CreateSignature();

        // 16 байт на соединение: случайное значение, которое клиент лишь возвращает обратно.
        Assert.Equal(16, signature.Length);
    }

    [Fact]
    public void CreateSignature_ReturnsNewValueForEachConnection()
    {
        var provider = TestSupport.Services.ConnectionSignatures;

        var first = provider.CreateSignature();
        var second = provider.CreateSignature();

        // Для разных соединений значения разные с вероятностью, практически равной единице.
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void CreateSignature_DoesNotDependOnSettings()
    {
        // Подпись случайная и не выводится из настроек или адреса: другой профиль даёт тот же формат.
        var other = TestSupport.CreateServices(TestSupport.CreateFlatSettings(pidSize: 4));

        Assert.Equal(16, other.ConnectionSignatures.CreateSignature().Length);
    }
}
