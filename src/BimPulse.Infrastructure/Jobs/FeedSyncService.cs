using BimPulse.Core.Models;
using BimPulse.Core.Services;
using BimPulse.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BimPulse.Infrastructure.Jobs;

// Runs on a timer: pulls every active source, deduplicates against known signals,
// enriches genuinely-new ones via Claude, and files them for editorial review in
// ClickUp. Failures in any one step are logged and never abort the whole run —
// Modo Operador is where a human sees and reacts to those failures.
public class FeedSyncService(
    IDbContextFactory<BimPulseDbContext> dbFactory,
    IServiceScopeFactory scopeFactory,
    ILogger<FeedSyncService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await SyncOnceAsync(stoppingToken);
            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task SyncOnceAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        using var scope = scopeFactory.CreateScope();
        var fetcher = scope.ServiceProvider.GetRequiredService<IFeedFetcher>();
        var dedup = scope.ServiceProvider.GetRequiredService<IDeduplicationService>();
        var aiEngine = scope.ServiceProvider.GetRequiredService<IAiEngine>();
        var clickUp = scope.ServiceProvider.GetRequiredService<IClickUpClient>();

        var run = new IngestionRun();
        db.IngestionRuns.Add(run);
        await db.SaveChangesAsync(ct);

        var hadErrors = false;
        var sources = await db.Sources.Where(s => s.IsActive).ToListAsync(ct);

        foreach (var source in sources)
        {
            run.SourcesProcessed++;

            IReadOnlyList<Signal> fetched;
            try
            {
                fetched = await fetcher.FetchAsync(source, ct);
            }
            catch (Exception ex)
            {
                hadErrors = true;
                logger.LogWarning(ex, "Failed to fetch source {SourceName}", source.Name);
                Log(db, run, source, IngestionLogLevel.Error, $"Fallo al obtener el feed: {ex.Message}");
                continue;
            }

            run.SignalsFound += fetched.Count;

            var existingUrls = await db.Signals.Where(s => s.SourceId == source.Id)
                .Select(s => s.Url).ToHashSetAsync(ct);

            foreach (var signal in fetched.Where(s => !existingUrls.Contains(s.Url)))
            {
                await ProcessNewSignalAsync(db, run, source, signal, dedup, aiEngine, clickUp, ct);
            }

            source.LastFetchedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        run.CompletedAt = DateTime.UtcNow;
        run.Status = hadErrors ? IngestionRunStatus.SucceededWithErrors : IngestionRunStatus.Succeeded;
        await db.SaveChangesAsync(ct);

        if (hadErrors)
        {
            await TryCreateAlertAsync(clickUp, run, ct);
        }
    }

    private async Task ProcessNewSignalAsync(
        BimPulseDbContext db,
        IngestionRun run,
        Source source,
        Signal signal,
        IDeduplicationService dedup,
        IAiEngine aiEngine,
        IClickUpClient clickUp,
        CancellationToken ct)
    {
        var duplicate = await dedup.FindLikelyDuplicateAsync(signal.Title, signal.PublishedAt, ct);
        if (duplicate is not null)
        {
            signal.VerificationStatus = VerificationStatus.Duplicate;
            signal.DuplicateOfSignalId = duplicate.Id;
            db.Signals.Add(signal);
            run.SignalsDuplicate++;
            Log(db, run, source, IngestionLogLevel.Info,
                $"'{signal.Title}' marcada como duplicado de la señal #{duplicate.Id}.");
            return;
        }

        db.Signals.Add(signal);
        run.SignalsNew++;
        await db.SaveChangesAsync(ct); // signal.Id is needed below and by future dedup lookups

        try
        {
            var since = signal.PublishedAt.AddDays(-30);
            var recentRelated = await db.Signals
                .Where(s => s.Id != signal.Id
                            && s.Category == signal.Category
                            && s.VerificationStatus == VerificationStatus.Verified
                            && s.PublishedAt >= since && s.PublishedAt <= signal.PublishedAt)
                .OrderByDescending(s => s.PublishedAt)
                .Take(15)
                .ToListAsync(ct);

            var enrichment = await aiEngine.EnrichAsync(signal, recentRelated, ct);
            signal.AiSummary = enrichment.AiSummary;
            signal.ActionGuidance = enrichment.ActionGuidance;
            signal.Category = enrichment.Category;
            signal.NoveltyScore = enrichment.NoveltyScore;
            signal.VerificationStatus = VerificationStatus.Verified;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI enrichment failed for signal {SignalId}", signal.Id);
            Log(db, run, source, IngestionLogLevel.Warning,
                $"No se pudo enriquecer '{signal.Title}' con IA: {ex.Message}");
        }

        try
        {
            signal.ClickUpTaskId = await clickUp.CreateSignalTaskAsync(signal, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "ClickUp task creation failed for signal {SignalId}", signal.Id);
            Log(db, run, source, IngestionLogLevel.Warning,
                $"No se pudo crear la tarea en ClickUp para '{signal.Title}': {ex.Message}");
        }
    }

    private async Task TryCreateAlertAsync(IClickUpClient clickUp, IngestionRun run, CancellationToken ct)
    {
        try
        {
            await clickUp.CreateIngestionAlertTaskAsync(run,
                $"Corrida #{run.Id}: {run.SourcesProcessed} fuentes procesadas, revisa los logs en Modo Operador.", ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to create ClickUp alert for run {RunId}", run.Id);
        }
    }

    private static void Log(BimPulseDbContext db, IngestionRun run, Source? source, IngestionLogLevel level, string message)
    {
        db.IngestionLogEntries.Add(new IngestionLogEntry
        {
            IngestionRunId = run.Id,
            SourceId = source?.Id,
            Level = level,
            Message = message
        });
    }
}
