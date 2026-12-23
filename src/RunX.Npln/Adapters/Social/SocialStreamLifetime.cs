using Microsoft.Extensions.Hosting;

namespace RunX.Npln.Adapters;

/// <summary>
/// Срок жизни потоков социальных служб. При остановке хоста Kestrel ждёт завершения идущих запросов
/// и не отменяет их сам: поток, который слушает только отмену вызова, задержал бы остановку на весь её таймаут
/// (измерено: 30 секунд). Токен остановки приложения срабатывает раньше остановки размещённых служб,
/// его слушает каждый поток вместе с отменой вызова, поэтому потоки завершаются при остановке хоста.
/// </summary>
public sealed class SocialStreamLifetime(IHostApplicationLifetime application)
{
    /// <summary>Сигнализирует при остановке хоста.</summary>
    public CancellationToken Stopping => application.ApplicationStopping;
}
