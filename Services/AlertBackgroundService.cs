using Microsoft.Extensions.Options;

namespace InventoryApi.Services;

/// <summary>Runs the low-stock / expiry check on a schedule (Alerts:CheckIntervalMinutes).</summary>
public class AlertBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AlertOptions _options;
    private readonly ILogger<AlertBackgroundService> _logger;

    public AlertBackgroundService(IServiceScopeFactory scopeFactory, IOptions<AlertOptions> options,
        ILogger<AlertBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Alert background checks are disabled.");
            return;
        }

        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<AlertService>();
                var result = await service.RunAsync(stoppingToken);
                _logger.LogInformation("Alert check done: {Created} new, {Resolved} resolved, {Open} open.",
                    result.Created, result.Resolved, result.OpenTotal);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Alert check failed.");
            }

            await Task.Delay(TimeSpan.FromMinutes(Math.Max(_options.CheckIntervalMinutes, 1)), stoppingToken);
        }
    }
}
