using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MultiSport.Api.Features.Events.Services;

/// <summary>
/// Servicio en segundo plano que finaliza automáticamente los eventos confirmados
/// cuyo instante de finalización (end_time_utc) ya transcurrió.
/// </summary>
public sealed class EventCompletionBackgroundService : BackgroundService
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(60);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EventCompletionBackgroundService> _logger;

    public EventCompletionBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<EventCompletionBackgroundService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Servicio de finalización automática de eventos iniciado con intervalo de {IntervalSeconds} segundos",
            PollingInterval.TotalSeconds);

        await RunSweepSafelyAsync(stoppingToken);

        using var timer = new PeriodicTimer(PollingInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunSweepSafelyAsync(stoppingToken);
        }
    }

    public async Task<int> ExecuteSweepAtAsync(DateTimeOffset utcNow, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
        return await eventService.CompleteExpiredEventsAsync(utcNow, ct);
    }

    private async Task RunSweepSafelyAsync(CancellationToken ct)
    {
        try
        {
            var completedCount = await ExecuteSweepAtAsync(DateTimeOffset.UtcNow, ct);
            if (completedCount > 0)
            {
                _logger.LogInformation(
                    "Finalización automática de eventos completó {CompletedCount} eventos expirados",
                    completedCount);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Detención normal del host
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante el barrido de finalización automática de eventos");
        }
    }
}
