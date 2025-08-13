using MtgDeckBuilderServices;
using System.Text.Json;

namespace ScryfallCrawlService
{
    public class ScryfallBulkDataWorker : BackgroundService
    {
        private readonly ILogger<ScryfallBulkDataWorker> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private const string StateFile = "currentScryfallCardBulk.state.json";

        public ScryfallBulkDataWorker(ILogger<ScryfallBulkDataWorker> logger, IServiceScopeFactory scopeFactory)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                DateTime nextRun = DateTime.UtcNow; // Default fallback

                bool stateExists = File.Exists(StateFile);
                if (stateExists)
                {
                    try
                    {
                        var stateJson = await File.ReadAllTextAsync(StateFile, stoppingToken);
                        var state = JsonSerializer.Deserialize<BulkState>(stateJson);
                        if (state?.NextRun != null)
                            nextRun = state.NextRun;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning("Could not read state file: {Message}", ex.Message);
                    }
                }

                bool downloadFile = false;
                var delay = nextRun - DateTime.UtcNow;
                if (delay > TimeSpan.Zero)
                {
                    _logger.LogInformation("Waiting until {NextRun} to restart bulk loader...", nextRun);
                    try
                    {
                        await Task.Delay(delay, stoppingToken);
                    }
                    catch (TaskCanceledException)
                    {
                        // Cancellation requested, exit gracefully
                        break;
                    }
                    downloadFile = true;
                }
                else if (!stateExists)
                    downloadFile = true;

                using var scope = _scopeFactory.CreateScope();
                var bulkDataLoaderService = scope.ServiceProvider.GetRequiredService<BulkDataLoaderService>();

                try
                {
                    // Pass cancellation token if LoadBulkDataAsync supports it
                    await bulkDataLoaderService.LoadBulkDataAsync(downloadFile, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // Cancellation requested, exit gracefully
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in LoadBulkDataAsync. Restarting process...");
                    continue; // Restart the loop
                }

                var stJson = await File.ReadAllTextAsync(StateFile, stoppingToken);
                var st = JsonSerializer.Deserialize<BulkState>(stJson);
                st.NextRun = st.NextRun.AddDays(7);
                await File.WriteAllTextAsync(StateFile, JsonSerializer.Serialize(st));
            }
        }

        private class BulkState
        {
            public DateTime NextRun { get; set; }
            public int Index { get; set; }
        }
    }
}
