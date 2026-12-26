using MtgDeckBuilderServices;
using ScryfallCrawlService;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

public class ScryfallCoordinatorWorker : BackgroundService
{
    private const string StateFileName = "ScryfallCrawlState.json";
    private readonly IServiceProvider _services;
    private readonly ILogger<ScryfallCoordinatorWorker> _logger;
    private readonly string _stateFilePath;
    private readonly TimeSpan _interval = TimeSpan.FromDays(7);

    public ScryfallCoordinatorWorker(IServiceProvider services, ILogger<ScryfallCoordinatorWorker> logger, IConfiguration configuration)
    {
        _services = services;
        _logger = logger;
        string dataDirectory = ResolveDataDirectory(configuration);
        Directory.CreateDirectory(dataDirectory);
        _stateFilePath = Path.Combine(dataDirectory, StateFileName);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var state = await LoadStateAsync();
            if (DateTime.UtcNow < state.NextRun)
            {
                await Task.Delay(state.NextRun - DateTime.UtcNow, stoppingToken);
                continue;
            }

            if (state.CurrentStep == Step.SetDownload)
            {
                // Run set download
                try
                {
                    using var scope = _services.CreateScope();
                    var setWorker = scope.ServiceProvider.GetRequiredService<ScryfallSetWorker>();
                    await setWorker.RunAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Set download failed; retrying in one minute.");
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                    continue;
                }
                state.CurrentStep = Step.BulkDownload;
                await SaveStateAsync(state);
            }

            if (state.CurrentStep == Step.BulkDownload)
            {
                using (var scope = _services.CreateScope())
                {
                    var bulkWorker = scope.ServiceProvider.GetRequiredService<ScryfallBulkDataWorker>();
                    bool downloadFresh = state.BulkIndex == 0;
                    try
                    {
                        int lastProcessedIndex = await bulkWorker.RunAsync(state.BulkIndex, downloadFresh, stoppingToken);
                        state.BulkIndex = lastProcessedIndex;
                    }
                    catch (BulkWorkerException ex)
                    {
                        _logger.LogError(ex, "Bulk worker failed, saving progress at index {Index}", ex.LastProcessedIndex);
                        state.BulkIndex = ex.LastProcessedIndex;
                        await SaveStateAsync(state);
                        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                        continue;
                    }
                    catch (OperationCanceledException)
                    {
                        _logger.LogWarning("Bulk worker cancelled, saving progress at index {Index}", state.BulkIndex);
                        await SaveStateAsync(state);
                        throw;
                    }
                }
                // If complete (all cards processed), reset for next week
                if (state.BulkIndex == 0)
                {
                    state.CurrentStep = Step.SetDownload;
                    // Only update NextRun if it's not already in the future
                    if (state.NextRun <= DateTime.UtcNow)
                    {
                        do
                        {
                            state.NextRun = state.NextRun.Add(_interval);
                        } while (state.NextRun <= DateTime.UtcNow);
                    }
                }
                await SaveStateAsync(state);
            }
        }
    }

    private async Task<StateModel> LoadStateAsync()
    {
        if (!File.Exists(_stateFilePath))
        {
            // Default state: start with SetDownload, index 0, run now
            return new StateModel
            {
                NextRun = DateTime.UtcNow,
                CurrentStep = Step.SetDownload,
                BulkIndex = 0
            };
        }

        try
        {
            using var stream = File.OpenRead(_stateFilePath);
            var state = await JsonSerializer.DeserializeAsync<StateModel>(stream);
            if (state == null)
                throw new InvalidOperationException("State file is empty or invalid.");
            return state;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load crawl state. Resetting to default.");
            return new StateModel
            {
                NextRun = DateTime.UtcNow,
                CurrentStep = Step.SetDownload,
                BulkIndex = 0
            };
        }
    }

    // In ScryfallCoordinatorWorker — add a static shared instance
    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    private async Task SaveStateAsync(StateModel state)
    {
        try
        {
            using var stream = File.Create(_stateFilePath);
            await JsonSerializer.SerializeAsync(stream, state, _jsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save crawl state.");
            throw;
        }
    }

    private class StateModel
    {
        public DateTime NextRun { get; set; }
        public Step CurrentStep { get; set; }
        public int BulkIndex { get; set; }
    }

    private static string ResolveDataDirectory(IConfiguration configuration)
    {
        var configuredPath = configuration["ScryfallData:Directory"];
        if (!string.IsNullOrWhiteSpace(configuredPath))
            return configuredPath;

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "MtgCustomDecksBuilder",
            "ScryfallCrawlService");
    }

    private enum Step { SetDownload, BulkDownload }
}