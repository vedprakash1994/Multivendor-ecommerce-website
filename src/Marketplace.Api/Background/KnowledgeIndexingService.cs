using Marketplace.Application.Ai.Rag;

namespace Marketplace.Api.Background;

/// <summary>
/// Keeps the assistant's knowledge index fresh: every N seconds, embed new or changed products and
/// help sections and remove hidden ones. Failures (for example Ollama not running) are logged and
/// retried on the next tick; the assistant keeps answering from the last good index.
/// </summary>
public sealed class KnowledgeIndexingService(IServiceScopeFactory scopes, RagOptions options, ILogger<KnowledgeIndexingService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.IndexIntervalSeconds <= 0) return;
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);   // let the API finish starting
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.IndexIntervalSeconds));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var report = await scope.ServiceProvider.GetRequiredService<KnowledgeIndexer>().SyncAsync(stoppingToken);
                if (report.Embedded > 0 || report.Removed > 0)
                    logger.LogInformation("Knowledge index updated: {Embedded} embedded, {Removed} removed, {Total} chunks in total.",
                        report.Embedded, report.Removed, report.Total);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Knowledge indexing failed; retrying in {Seconds} s.", options.IndexIntervalSeconds);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
