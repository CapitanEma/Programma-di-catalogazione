using MagicCatalog.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MagicCatalog.Web.Catalog;

/// <summary>Aggiorna il catalogo in background: all'avvio se ha più di 24 ore, poi una volta al giorno.</summary>
public sealed class CatalogUpdateService(
    IServiceScopeFactory scopes, TimeProvider time, ILogger<CatalogUpdateService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    private static readonly TimeSpan FirstRetry = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var failures = 0;
        while (true)
        {
            TimeSpan wait;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
                var last = await database.CatalogUpdates
                    .Where(update => update.Outcome == UpdateOutcome.Succeeded)
                    .MaxAsync(update => (DateTimeOffset?)update.StartedAt, stoppingToken);
                wait = last + Interval - time.GetUtcNow() ?? TimeSpan.Zero;
                if (wait <= TimeSpan.Zero)
                {
                    var update = await scope.ServiceProvider.GetRequiredService<CatalogImporter>().RunAsync(stoppingToken);
                    failures = update?.Outcome == UpdateOutcome.Failed ? failures + 1 : 0;
                    wait = update?.Outcome == UpdateOutcome.Succeeded ? Interval : RetryDelay(failures);
                }
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                // Per esempio il database è fermo: un errore qui non deve chiudere l'app.
                logger.LogError(error, "Aggiornamento del catalogo non riuscito.");
                wait = RetryDelay(++failures);
            }

            await Task.Delay(wait, time, stoppingToken);
        }
    }

    // 1, 2, 4... fino a 24 ore: ogni tentativo può scaricare di nuovo centinaia di MB.
    private static TimeSpan RetryDelay(int failures) =>
        TimeSpan.FromHours(Math.Min(FirstRetry.TotalHours * Math.Pow(2, Math.Max(failures - 1, 0)), Interval.TotalHours));
}
