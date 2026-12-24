using MtgDeckBuilderServices;

namespace ScryfallCrawlService
{
    public class ScryfallBulkDataWorker
    {
        private readonly ILogger<ScryfallBulkDataWorker> _logger;
        private readonly IServiceScopeFactory _scopeFactory;

        public ScryfallBulkDataWorker(ILogger<ScryfallBulkDataWorker> logger, IServiceScopeFactory scopeFactory)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
        }

        /// <summary>
        /// Runs the bulk data process, resuming at the given index and optionally downloading fresh data.
        /// Returns the last processed index (or 0 if complete).
        /// </summary>
        public async Task<int> RunAsync(int startIndex, bool downloadFresh, CancellationToken stoppingToken)
        {
            int lastProcessedIndex = startIndex;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var bulkDataLoaderService = scope.ServiceProvider.GetRequiredService<ScryfallBulkDataLoaderService>();

                lastProcessedIndex = await bulkDataLoaderService.LoadBulkDataAsync(startIndex, downloadFresh, stoppingToken);
                return lastProcessedIndex;
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning("Bulk data loading was cancelled.");
                throw new BulkWorkerException("Bulk worker failed", lastProcessedIndex, ex);
            }
catch (BulkWorkerException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in bulk data loading.");
                throw new BulkWorkerException("Bulk worker failed", lastProcessedIndex, ex);
            }
        }
    }
}


///////////////////////////////////////OLD BACKGROUND WORKER
//using MtgDeckBuilderServices;
//using System.Text.Json;

//namespace ScryfallCrawlService
//{
//    public class ScryfallBulkDataWorker : BackgroundService
//    {
//        private readonly ILogger<ScryfallBulkDataWorker> _logger;
//        private readonly IServiceScopeFactory _scopeFactory;
//        private const string StateFile = "currentScryfallCardBulk.state.json";

//        public ScryfallBulkDataWorker(ILogger<ScryfallBulkDataWorker> logger, IServiceScopeFactory scopeFactory)
//        {
//            _logger = logger;
//            _scopeFactory = scopeFactory;
//        }

//        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
//        {
//            while (!stoppingToken.IsCancellationRequested)
//            {
//                DateTime nextRun = DateTime.UtcNow; // Default fallback

//                bool stateExists = File.Exists(StateFile);
//                if (stateExists)
//                {
//                    try
//                    {
//                        var stateJson = await File.ReadAllTextAsync(StateFile, stoppingToken);
//                        var state = JsonSerializer.Deserialize<BulkState>(stateJson);
//                        if (state?.NextRun != null)
//                            nextRun = state.NextRun;
//                    }
//                    catch (Exception ex)
//                    {
//                        _logger.LogWarning("Could not read state file: {Message}", ex.Message);
//                    }
//                }

//                bool downloadFile = false;
//                var delay = nextRun - DateTime.UtcNow;
//                if (delay > TimeSpan.Zero)
//                {
//                    _logger.LogInformation("Waiting until {NextRun} to restart bulk loader...", nextRun);
//                    try
//                    {
//                        await Task.Delay(delay, stoppingToken);
//                    }
//                    catch (TaskCanceledException)
//                    {
//                        // Cancellation requested, exit gracefully
//                        break;
//                    }
//                    downloadFile = true;
//                }
//                else if (!stateExists)
//                    downloadFile = true;

//                using var scope = _scopeFactory.CreateScope();
//                var bulkDataLoaderService = scope.ServiceProvider.GetRequiredService<BulkDataLoaderService>();

//                try
//                {
//                    // Pass cancellation token if LoadBulkDataAsync supports it
//                    await bulkDataLoaderService.LoadBulkDataAsync(downloadFile, stoppingToken);
//                }
//                catch (OperationCanceledException)
//                {
//                    // Cancellation requested, exit gracefully
//                    break;
//                }
//                catch (Exception ex)
//                {
//                    _logger.LogError(ex, "Error in LoadBulkDataAsync. Restarting process...");
//                    continue; // Restart the loop
//                }

//                var stJson = await File.ReadAllTextAsync(StateFile, stoppingToken);
//                var st = JsonSerializer.Deserialize<BulkState>(stJson);
//                st.NextRun = st.NextRun.AddDays(7);
//                await File.WriteAllTextAsync(StateFile, JsonSerializer.Serialize(st));
//            }
//        }

//        public async Task RunAsync(int startIndex, CancellationToken stoppingToken)
//        {
//            // Use startIndex to resume progress if needed
//            // Update index as you process, and persist progress as needed
//            await LoadBulkDataAsync(startIndex, stoppingToken);
//        }

//        // Add a method to handle the actual bulk loading, using startIndex
//        private async Task LoadBulkDataAsync(int startIndex, CancellationToken stoppingToken)
//        {
//            using var scope = _scopeFactory.CreateScope();
//            var bulkDataLoaderService = scope.ServiceProvider.GetRequiredService<BulkDataLoaderService>();

//            try
//            {
//                // Your bulk data loading logic here, using startIndex
//                await bulkDataLoaderService.LoadBulkDataAsync(true, stoppingToken);
//            }
//            catch (OperationCanceledException)
//            {
//                // Cancellation requested, exit gracefully
//                return;
//            }
//            catch (Exception ex)
//            {
//                _logger.LogError(ex, "Error in LoadBulkDataAsync with startIndex. Process terminated.");
//                throw; // Rethrow the exception to propagate the error
//            }
//        }

//        private class BulkState
//        {
//            public DateTime NextRun { get; set; }
//            public int Index { get; set; }
//        }
//    }
//}
