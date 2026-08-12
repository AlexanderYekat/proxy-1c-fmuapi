namespace CtoCSharpProxyFmu;

/// <summary>
/// Фоновый опрос Delphi/FMU каждые 15 с — кеш для GET /health?cached=1.
/// </summary>
public sealed class HealthCacheHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    private readonly HealthChecker _healthChecker;
    private readonly HealthSnapshotStore _snapshotStore;
    private readonly ILogger<HealthCacheHostedService> _logger;

    public HealthCacheHostedService(
        HealthChecker healthChecker,
        HealthSnapshotStore snapshotStore,
        ILogger<HealthCacheHostedService> logger)
    {
        _healthChecker = healthChecker;
        _snapshotStore = snapshotStore;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Первый probe сразу при старте
        await RefreshAsync(stoppingToken);

        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RefreshAsync(stoppingToken);
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var report = await _healthChecker.CheckAsync(cancellationToken);
            _snapshotStore.Update(report);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // shutdown
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось обновить кеш health");
        }
    }
}
