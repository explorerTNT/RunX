using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// UDP-отвеччик STUN: отвечает на Binding Request успешным ответом с тем же идентификатором
/// транзакции. Настоящий Switch закрывает соединение NPLN примерно через шесть секунд после
/// ListLatencyMeasurementServers, если серверы задержки не отвечают на пробы, поэтому
/// отвеччик обязателен там, где нет coturn. Останавливается вместе с хостом.
/// </summary>
public sealed class StunResponder(NplnSessionsOptions options, ILogger<StunResponder> logger) : BackgroundService
{
    private UdpClient? _udp;
    private long _answered;
    private long _dropped;

    /// <summary>Порт, на котором отвеччик слушает. Известен после запуска хоста; 0 в настройках даёт свободный порт.</summary>
    public int Port => (_udp?.Client.LocalEndPoint as IPEndPoint)?.Port ?? 0;

    public long Answered => Interlocked.Read(ref _answered);

    public long Dropped => Interlocked.Read(ref _dropped);

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.StunResponderEnabled)
        {
            return Task.CompletedTask;
        }

        var listen = IPAddress.TryParse(string.IsNullOrWhiteSpace(options.StunListenAddress) ? "0.0.0.0" : options.StunListenAddress, out var address)
            ? address
            : IPAddress.Any;
        try
        {
            _udp = new UdpClient(new IPEndPoint(listen, options.StunPort));
        }
        catch (SocketException exception)
        {
            // Порт занят, например coturn на том же хосте: остальной сервер продолжает работать.
            logger.LogError(exception, "UDP-отвеччик STUN не занял порт {Port}", options.StunPort);
            return Task.CompletedTask;
        }

        logger.LogInformation("UDP-отвеччик STUN слушает порт {Port}", Port);
        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var udp = _udp!;
        while (!stoppingToken.IsCancellationRequested)
        {
            UdpReceiveResult received;
            try
            {
                received = await udp.ReceiveAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException)
            {
                // Например, ICMP «порт недоступен» от прошлой отправки: приём продолжается.
                continue;
            }

            if (!StunBinding.IsBindingRequest(received.Buffer))
            {
                Interlocked.Increment(ref _dropped);
                continue;
            }

            try
            {
                var response = StunBinding.SuccessResponse(received.Buffer, received.RemoteEndPoint);
                await udp.SendAsync(response, received.RemoteEndPoint, stoppingToken).ConfigureAwait(false);
                Interlocked.Increment(ref _answered);
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException or OperationCanceledException)
            {
                // Недоставленный ответ не мешает следующему.
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _udp?.Dispose();
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("UDP-отвеччик STUN остановлен: ответов {Answered}, пропущено пакетов {Dropped}", Answered, Dropped);
    }
}
