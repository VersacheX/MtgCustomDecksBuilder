using BObj.Scryfall;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
//using Newtonsoft.Json;
//using Newtonsoft.Json.Linq;
using Persistence.Schema;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;


namespace MtgDeckBuilderServices
{
    public class ScryfallBulkDataLoaderService
    {
        //private readonly IMemoryCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly MtgCustomDecksBuilderContext _masterContext;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly string _bulkDataFilePath;

        public ScryfallBulkDataLoaderService(/*IMemoryCache cache,*/ IHttpClientFactory httpClientFactory, MtgCustomDecksBuilderContext masterContext, IServiceScopeFactory scopeFactory, IConfiguration configuration)
        {
            //_cache = cache;
            _httpClientFactory = httpClientFactory;
            _masterContext = masterContext;
            _scopeFactory = scopeFactory;

            var dataDirectory = ResolveDataDirectory(configuration);
            Directory.CreateDirectory(dataDirectory);
            _bulkDataFilePath = Path.Combine(dataDirectory, "currentScryfallCardBulk.json");
        }

        //internal class BulkState { public DateTime NextRun { get; set; } public int Index { get; set; } }
        public async Task<int> LoadBulkDataAsync(int startIndex, bool downloadFresh, CancellationToken cancellationToken)
        {
            int batchSize = 500;
            int currentIndex = 0;

            // Download fresh data if requested
            if (downloadFresh || !File.Exists(_bulkDataFilePath))
            {
                string bulkDataUrl = "https://api.scryfall.com/bulk-data";
                using (HttpClient client = _httpClientFactory.CreateClient())
                {
                    SetDefaultRequestHeaders(client);

                    HttpResponseMessage response = await client.GetAsync(bulkDataUrl, cancellationToken);
                    response.EnsureSuccessStatusCode();

                    string responseBody = await DecompressResponseAsync(response.Content);
                    using var doc = JsonDocument.Parse(responseBody);
                    var dataArray = doc.RootElement.GetProperty("data").EnumerateArray();
                    string? downloadUrl = null;
                    foreach (var d in dataArray)
                    {
                        if (d.GetProperty("type").GetString() == "all_cards")
                        {
                            downloadUrl = d.TryGetProperty("jsonl_download_uri", out var uriEl)
                                ? uriEl.GetString()
                                : d.GetProperty("download_uri").GetString();
                            break;
                        }
                    }
                    if (downloadUrl != null)
                    {
                        HttpResponseMessage bulkDataResponse = await client.GetAsync(
                            downloadUrl,
                            HttpCompletionOption.ResponseHeadersRead,  // ← stream content, don't buffer
                            cancellationToken);

                        bulkDataResponse.EnsureSuccessStatusCode();

                        using var decompressed = await GetDecompressedCardResponseStreamAsync(bulkDataResponse.Content);
                        using var reader = new StreamReader(decompressed);
                        using var writer = new StreamWriter(_bulkDataFilePath, false, new UTF8Encoding(false));
                        char[] buffer = new char[81920];
                        int read;
                        while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            await writer.WriteAsync(buffer, 0, read);
                        }
                        await writer.FlushAsync();
                    }
                    else
                    {
                        throw new InvalidOperationException("Default cards bulk data not found.");
                    }
                }
                // Reset index if fresh download
                startIndex = 0;
            }

            // Streaming and batch processing using System.Text.Json
            using var fileStream = File.OpenRead(_bulkDataFilePath);
            var batch = new List<ScryfallCardDto>(batchSize);
            int lastCommittedIndex = startIndex;

            try
            {
                bool isJsonArray = await IsJsonArrayAsync(fileStream, cancellationToken);
                fileStream.Position = 0;

                if (isJsonArray)
                {
                    await foreach (var card in JsonSerializer.DeserializeAsyncEnumerable<ScryfallCardDto>(fileStream, _deserializeOptions, cancellationToken))
                    {
                        currentIndex++;
                        if (currentIndex <= startIndex)
                            continue;

                        if (card?.Id != null)
                            batch.Add(card);

                        if (batch.Count == batchSize)
                        {
                            ApplyChangesToBatch(batch);
                            _masterContext.SaveChanges();
                            _masterContext.ChangeTracker.Clear();
                            batch.Clear();
                            lastCommittedIndex = currentIndex;
                        }
                    }
                }
                else
                {
                    using var reader = new StreamReader(fileStream, Encoding.UTF8);
                    string? line;
                    while ((line = await reader.ReadLineAsync()) != null)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        line = line.Trim();
                        if (string.IsNullOrWhiteSpace(line))
                            continue;

                        currentIndex++;
                        if (currentIndex <= startIndex)
                            continue;

                        try
                        {
                            var card = JsonSerializer.Deserialize<ScryfallCardDto>(line, _deserializeOptions);
                            if (card?.Id != null)
                                batch.Add(card);
                        }
                        catch
                        {
                        }

                        if (batch.Count == batchSize)
                        {
                            ApplyChangesToBatch(batch);
                            _masterContext.SaveChanges();
                            _masterContext.ChangeTracker.Clear();
                            batch.Clear();
                            lastCommittedIndex = currentIndex;
                        }
                    }
                }


                // Process any remaining cards
                if (batch.Count > 0)
                {
                    ApplyChangesToBatch(batch);
                    await SaveBatchAsync();
                    lastCommittedIndex = currentIndex;
                }

                currentIndex = 0;
            }
            catch (OperationCanceledException ex)
            {
                await LogExceptionToDatabaseAsync(ex, lastCommittedIndex);
                throw new BulkWorkerException("Bulk data loading failed", lastCommittedIndex, ex);
            }
            catch (Exception ex)
            {
                await LogExceptionToDatabaseAsync(ex, lastCommittedIndex);
                throw new BulkWorkerException("Bulk data loading failed", lastCommittedIndex, ex);
            }

            // Return the last processed index so the coordinator can persist it
            return currentIndex;
        }

        private static async Task<bool> IsJsonArrayAsync(Stream stream, CancellationToken cancellationToken)
        {
            if (!stream.CanSeek)
                return false;

            long originalPosition = stream.Position;
            try
            {
                byte[] buffer = new byte[1];
                while (await stream.ReadAsync(buffer, 0, 1, cancellationToken) > 0)
                {
                    char c = (char)buffer[0];
                    if (!char.IsWhiteSpace(c))
                        return c == '[';
                }

                return false;
            }
            finally
            {
                stream.Position = originalPosition;
            }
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

        //public async Task<int> LoadBulkDataAsync_old(int startIndex, bool downloadFresh, CancellationToken cancellationToken)
        //{
        //    string bulkDataFile = "currentScryfallCardBulk.json";
        //    int batchSize = 500;
        //    int currentIndex = 0;

        //    // Download fresh data if requested
        //    if (downloadFresh || !File.Exists(bulkDataFile))
        //    {
        //        string bulkDataUrl = "https://api.scryfall.com/bulk-data";
        //        using (HttpClient client = _httpClientFactory.CreateClient())
        //        {
        //            SetDefaultRequestHeaders(client);

        //            HttpResponseMessage response = await client.GetAsync(bulkDataUrl, cancellationToken);
        //            response.EnsureSuccessStatusCode();

        //            string responseBody = await DecompressResponseAsync(response.Content);
        //            JObject bulkData = JObject.Parse(responseBody);

        //            var defaultCardsData = bulkData["data"].FirstOrDefault(d => d["type"].ToString() == "all_cards");
        //            if (defaultCardsData != null)
        //            {
        //                string downloadUrl = defaultCardsData["download_uri"].ToString();
        //                HttpResponseMessage bulkDataResponse = await client.GetAsync(downloadUrl, cancellationToken);
        //                bulkDataResponse.EnsureSuccessStatusCode();

        //                using var decompressed = await GetDecompressedCardResponseStreamAsync(bulkDataResponse.Content);
        //                using var reader = new StreamReader(decompressed);
        //                using var writer = new StreamWriter(bulkDataFile, false, Encoding.UTF8);
        //                char[] buffer = new char[81920];
        //                int read;
        //                while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
        //                {
        //                    cancellationToken.ThrowIfCancellationRequested();
        //                    await writer.WriteAsync(buffer, 0, read);
        //                }
        //                await writer.FlushAsync();
        //            }
        //            else
        //            {
        //                throw new InvalidOperationException("Default cards bulk data not found.");
        //            }
        //        }
        //        // Reset index if fresh download
        //        startIndex = 0;
        //    }

        //    // Streaming and batch processing
        //    using var fileStream = File.OpenRead(bulkDataFile);
        //    using var streamReader = new StreamReader(fileStream, Encoding.UTF8);
        //    using var jsonReader = new JsonTextReader(streamReader);

        //    var serializer = new JsonSerializer();
        //    var batch = new List<ScryfallCardDto>(batchSize);

        //    try
        //    {
        //        while (await jsonReader.ReadAsync(cancellationToken))
        //        {
        //            cancellationToken.ThrowIfCancellationRequested();

        //            if (jsonReader.TokenType == JsonToken.StartObject)
        //            {
        //                currentIndex++;
        //                if (currentIndex <= startIndex)
        //                    continue;

        //                var card = serializer.Deserialize<ScryfallCardDto>(jsonReader);

        //                if (card.Id != null)
        //                    batch.Add(card);

        //                if (batch.Count == batchSize)
        //                {
        //                    ApplyChangesToBatch(batch);

        //                    _masterContext.SaveChanges();
        //                    _masterContext.ChangeTracker.Clear();

        //                    // Let the coordinator persist currentIndex as needed
        //                    batch.Clear();
        //                }
        //            }
        //        }

        //        // Process any remaining cards
        //        if (batch.Count > 0)
        //        {
        //            ApplyChangesToBatch(batch);

        //            _masterContext.SaveChanges();
        //            _masterContext.ChangeTracker.Clear();
        //        }

        //        currentIndex = 0;
        //    }
        //    catch (OperationCanceledException ex)
        //    {
        //        await LogExceptionToDatabaseAsync(ex, currentIndex);
        //        throw new BulkWorkerException("Bulk data loading failed", currentIndex, ex);
        //    }
        //    catch (Exception ex)
        //    {
        //        await LogExceptionToDatabaseAsync(ex, currentIndex);
        //        throw new BulkWorkerException("Bulk data loading failed", currentIndex, ex);
        //    }

        //    // Return the last processed index so the coordinator can persist it
        //    return currentIndex;
        //}

        private void ApplyChangesToBatch(List<ScryfallCardDto>? batch)
        {
            var batchIds = batch.Select(cardDto => cardDto.Id).ToList();
            var existingCards = _masterContext.ScryfallCards
                .Where(x => batchIds.Contains(x.Id))
                .Include(x => x.ScryfallCardImageUris)
                .Include(x => x.ScryfallCardLegalities)
                .Include(x => x.ScryfallCardPrices)
                .Include(x => x.ScryfallCardPurchaseUris)
                .Include(x => x.ScryfallCardRelatedUris)
                .Include(x => x.ScryfallCardFaces)
                .ToDictionary(x => x.Id);

            var insertList = new List<ScryfallCard>();
            var updateList = new List<(ScryfallCard existing, ScryfallCardDto incoming)>();

            foreach (var cardDto in batch)
            {
                if (existingCards.TryGetValue(cardDto.Id, out var existingCard))
                    updateList.Add((existingCard, cardDto));
                else
                    insertList.Add(cardDto.ToSchema());
            }

            // Insert new cards
            if (insertList.Count > 0)
            {
                _masterContext.ScryfallCards.AddRange(insertList);
            }

            // Update existing cards
            foreach (var (existing, incomingDto) in updateList)
            {
                var existDto = new ScryfallCardDto(existing);
                string dlSerialized = JsonSerializer.Serialize(incomingDto);
                string existSerialized = JsonSerializer.Serialize(existDto);

                string dlHash = ComputeSha256Hash(dlSerialized);
                string existHash = ComputeSha256Hash(existSerialized);

                if (dlHash != existHash)
                {
                    var updated = incomingDto.ToSchema(existing.ScryfallCardPk);
                    var cardChangeReport = ScryfallCardDto.CompareChanges(existDto, incomingDto);

                    if (cardChangeReport.MainCardChanged)
                        ApplyChanges(existing, updated, _masterContext);
                    if (cardChangeReport.ImageUrisChanged)
                        ApplyChanges(existing.ScryfallCardImageUris.First(), updated.ScryfallCardImageUris.First(), _masterContext);
                    if (cardChangeReport.LegalitiesChanged)
                        ApplyChanges(existing.ScryfallCardLegalities.First(), updated.ScryfallCardLegalities.First(), _masterContext);
                    if (cardChangeReport.PurchaseUrisChanged)
                        ApplyChanges(existing.ScryfallCardPurchaseUris.First(), updated.ScryfallCardPurchaseUris.First(), _masterContext);
                    if (cardChangeReport.RelatedUrisChanged)
                        ApplyChanges(existing.ScryfallCardRelatedUris.First(), updated.ScryfallCardRelatedUris.First(), _masterContext);
                    if (cardChangeReport.CardFacesChanged)
                    {
                        var filteredUpdatedFaces = updated.ScryfallCardFaces.GroupBy(x => x.Name).Select(x => x.FirstOrDefault());

                        for (int i = 0; i < filteredUpdatedFaces.Count(); i++)
                        {
                            var currentFace = filteredUpdatedFaces.ElementAt(i);
                            var existFace = existing.ScryfallCardFaces
                                .FirstOrDefault(x => x.Name == currentFace.Name);
                            if (existFace != null)
                            {
                                ApplyChanges(existFace, currentFace, _masterContext);

                                //apply changes doesn't save lists so we need to go through image_uris
                            }
                            else
                            {
                                currentFace.ScryfallCardFk = existing.ScryfallCardPk;
                                existing.ScryfallCardFaces.Add(currentFace);
                            }
                        }
                    }
                }
            }
        }

        private static void ApplyChanges<T>(T tracked, T updated, DbContext ctx) where T : class
        {
            var entry = ctx.Entry(tracked);
            var props = typeof(T).GetProperties();

            foreach (var prop in props)
            {
                if (!prop.CanRead || !prop.CanWrite)
                    continue;

                var propType = prop.PropertyType;
                var nameLower = prop.Name.ToLower();

                // Skip PK, FK, and navigation/collection properties
                if (nameLower.EndsWith("pk") || nameLower.EndsWith("fk"))
                    continue;
                if (typeof(IEnumerable<object>).IsAssignableFrom(propType) && propType != typeof(string))
                    continue;
                if (!IsSimpleType(propType))
                    continue;

                var updatedValue = prop.GetValue(updated);
                prop.SetValue(tracked, updatedValue);
                entry.Property(prop.Name).IsModified = true;
            }
        }

        /// <summary>
        /// Determines if a type is a basic scalar type safe for copying
        /// </summary>
        private static bool IsSimpleType(Type type)
        {
            var typeInfo = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
            return
                type.IsPrimitive ||
                type == typeof(string) ||
                type == typeof(decimal) ||
                type == typeof(DateTime) ||
                type == typeof(Guid) ||
                type == typeof(DateTimeOffset) ||
                type == typeof(TimeSpan) ||
                type == typeof(byte[]) ||
                Convert.GetTypeCode(type) != TypeCode.Object;
        }

        // Define once, outside the loop (or as a static field)
        private static readonly JsonSerializerOptions _deserializeOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private static string ComputeSha256Hash(string rawJson)
        {
            using var sha256 = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(rawJson);
            var hashBytes = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }

        private async Task SaveBatchAsync()
        {
            await _masterContext.SaveChangesAsync();
            _masterContext.ChangeTracker.Clear();
        }

        private async Task<Stream> GetDecompressedCardResponseStreamAsync(HttpContent content)
        {
            var stream = await content.ReadAsStreamAsync();
            var encoding = string.Join(",", content.Headers.ContentEncoding);
            var contentType = content.Headers.ContentType?.MediaType ?? string.Empty;

            // HttpClient may have already decompressed (stripping Content-Encoding header),
            // or the file is a .gz static download advertised via Content-Type.
            if (encoding.Contains("gzip") || contentType.Contains("gzip") || contentType.Contains("x-gzip"))
                return new GZipStream(stream, CompressionMode.Decompress);

            if (encoding.Contains("deflate"))
                return new DeflateStream(stream, CompressionMode.Decompress);

            if (encoding.Contains("br"))
                return new BrotliStream(stream, CompressionMode.Decompress);

            // No Content-Encoding: either already decompressed by HttpClient, or plain stream.
            return stream;
        }


        private async Task<string> DecompressResponseAsync(HttpContent content)
        {
            using (var stream = await content.ReadAsStreamAsync())
            {
                var encoding = content.Headers.ContentEncoding.ToString();
                Stream decompressedStream;

                if (encoding.Contains("gzip"))
                {
                    decompressedStream = new GZipStream(stream, CompressionMode.Decompress);
                }
                else if (encoding.Contains("deflate"))
                {
                    decompressedStream = new DeflateStream(stream, CompressionMode.Decompress);
                }
                else if (encoding.Contains("br"))
                {
                    decompressedStream = new BrotliStream(stream, CompressionMode.Decompress);
                }
                else
                {
                    throw new NotSupportedException($"Encoding '{encoding}' is not supported.");
                }

                using (decompressedStream)
                using (var reader = new StreamReader(decompressedStream))
                {
                    return await reader.ReadToEndAsync();
                }
            }
        }

        public void SetDefaultRequestHeaders(HttpClient client)
        {
            client.DefaultRequestHeaders.Clear();
            client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7");
            client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br, zstd");
            client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
            client.DefaultRequestHeaders.Add("Cache-Control", "max-age=0");
            //client.DefaultRequestHeaders.Add("If-None-Match", "W/\"005556771afc5c004dcf8de24d31eea2\"");
            client.DefaultRequestHeaders.Add("Priority", "u=0, i");
            client.DefaultRequestHeaders.Add("sec-ch-ua", "\"Chromium\";v=\"128\", \"Not;A=Brand\";v=\"24\", \"Microsoft Edge\";v=\"128\"");
            client.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
            client.DefaultRequestHeaders.Add("sec-ch-ua-platform", "\"Windows\"");
            client.DefaultRequestHeaders.Add("sec-fetch-dest", "document");
            client.DefaultRequestHeaders.Add("sec-fetch-mode", "navigate");
            client.DefaultRequestHeaders.Add("sec-fetch-site", "none");
            client.DefaultRequestHeaders.Add("sec-fetch-user", "?1");
            client.DefaultRequestHeaders.Add("Upgrade-Insecure-Requests", "1");
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/128.0.0.0 Safari/537.36 Edg/128.0.0.0");
        }

        private async Task LogExceptionToDatabaseAsync(Exception ex, int? stateIndex)
        {
            if (ex is OperationCanceledException || ex is TaskCanceledException)
                return;
            
            var errorLog = new BulkDataErrorLog
            {
                LoggedAtUtc = DateTime.UtcNow,
                ExceptionType = ex.GetType().FullName ?? "Unknown",
                Message = ex.Message,
                StackTrace = ex.StackTrace,
                InnerException = ex.InnerException?.ToString(),
                StateIndex = stateIndex,
                ErrorSource = AppDomain.CurrentDomain.FriendlyName
            };

            using var scope = _scopeFactory.CreateScope();
            var logContext = scope.ServiceProvider.GetRequiredService<MtgCustomDecksBuilderContext>();
            logContext.BulkDataErrorLogs.Add(errorLog);
            await logContext.SaveChangesAsync();
        }
    }
}
