using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Calliqo.Api.Infrastructure.Authentication;

public sealed class AuthenticationSessionCleanupService : BackgroundService
{
    private readonly PostgresTicketStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AuthenticationSessionCleanupService> _logger;

    public AuthenticationSessionCleanupService(
        PostgresTicketStore store,
        TimeProvider timeProvider,
        ILogger<AuthenticationSessionCleanupService> logger)
    {
        _store = store;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromMinutes(5),
            _timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    var deleted = await _store.DeleteExpiredAsync(
                        cancellationToken: stoppingToken);

                    _logger.LogInformation(
                        "Expired session cleanup removed {DeletedCount} records.",
                        deleted);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(
                        "Expired session cleanup failed ({FailureType}); " +
                        "retrying next interval.",
                        exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Application shutdown cancels the timer normally.
        }
    }
}