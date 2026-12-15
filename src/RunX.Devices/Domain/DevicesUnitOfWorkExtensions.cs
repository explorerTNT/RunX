using RunX.Devices.Ports;

namespace RunX.Devices.Domain;

/// <summary>
/// Выполнение сценария в транзакции единицы работы: транзакция открывается перед действием
/// и подтверждается только при успехе. Ошибка домена и исключение откатывают её, поэтому
/// запись устройства и проверка лимита либо проходят целиком, либо не проходят вовсе.
/// </summary>
internal static class DevicesUnitOfWorkExtensions
{
    /// <summary>Выполняет действие без значения в транзакции и возвращает его результат.</summary>
    public static async Task<DevicesResult> ExecuteAsync(
        this IDeviceUnitOfWork unitOfWork,
        Func<CancellationToken, Task<DevicesResult>> action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        var error = await RunAsync(unitOfWork, async token => (await action(token)).Error, cancellationToken);
        return error is { } code ? DevicesResult.Fail(code) : DevicesResult.Ok();
    }

    /// <summary>Выполняет действие со значением в транзакции и возвращает его результат.</summary>
    public static async Task<DevicesResult<T>> ExecuteAsync<T>(
        this IDeviceUnitOfWork unitOfWork,
        Func<CancellationToken, Task<DevicesResult<T>>> action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        var value = default(T)!;
        var error = await RunAsync(
            unitOfWork,
            async token =>
            {
                var result = await action(token);
                if (result.IsError)
                {
                    return result.Error;
                }

                value = result.Value;
                return null;
            },
            cancellationToken);
        return error is { } code ? DevicesResult<T>.Fail(code) : DevicesResult<T>.Ok(value);
    }

    // Возвращает ошибку домена или null при успехе. Транзакция подтверждается только при успехе.
    private static async Task<DevicesError?> RunAsync(
        IDeviceUnitOfWork unitOfWork,
        Func<CancellationToken, Task<DevicesError?>> action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        cancellationToken.ThrowIfCancellationRequested();

        await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var error = await action(cancellationToken);
            if (error is null)
            {
                await unitOfWork.CommitAsync(cancellationToken);
            }
            else
            {
                await RollbackQuietlyAsync(unitOfWork);
            }

            return error;
        }
        catch
        {
            await RollbackQuietlyAsync(unitOfWork);
            throw;
        }
    }

    // Откат после сбоя не должен перекрыть исходное исключение.
    private static async Task RollbackQuietlyAsync(IDeviceUnitOfWork unitOfWork)
    {
        try
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            // Исходная ошибка важнее ошибки отката: хранилище всё равно не приняло транзакцию.
        }
    }
}
