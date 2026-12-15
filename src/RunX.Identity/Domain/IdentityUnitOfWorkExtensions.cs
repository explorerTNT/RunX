using RunX.Identity.Ports;

namespace RunX.Identity.Domain;

/// <summary>
/// Выполнение сценария в транзакции единицы работы: транзакция открывается перед действием
/// и подтверждается только при успехе. Ошибка домена и исключение откатывают её, поэтому
/// запись аккаунта и учётных данных либо проходит целиком, либо не проходит вовсе.
/// </summary>
internal static class IdentityUnitOfWorkExtensions
{
    /// <summary>Выполняет действие без значения в транзакции и возвращает его результат.</summary>
    public static async Task<IdentityResult> ExecuteAsync(
        this IIdentityUnitOfWork unitOfWork,
        Func<CancellationToken, Task<IdentityResult>> action,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        var error = await RunAsync(unitOfWork, async token => (await action(token)).Error, cancellationToken);
        return error is { } code ? IdentityResult.Fail(code) : IdentityResult.Ok();
    }

    /// <summary>Выполняет действие со значением в транзакции и возвращает его результат.</summary>
    public static async Task<IdentityResult<T>> ExecuteAsync<T>(
        this IIdentityUnitOfWork unitOfWork,
        Func<CancellationToken, Task<IdentityResult<T>>> action,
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
        return error is { } code ? IdentityResult<T>.Fail(code) : IdentityResult<T>.Ok(value);
    }

    // Возвращает ошибку домена или null при успехе. Транзакция подтверждается только при успехе.
    private static async Task<IdentityError?> RunAsync(
        IIdentityUnitOfWork unitOfWork,
        Func<CancellationToken, Task<IdentityError?>> action,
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
    private static async Task RollbackQuietlyAsync(IIdentityUnitOfWork unitOfWork)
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
