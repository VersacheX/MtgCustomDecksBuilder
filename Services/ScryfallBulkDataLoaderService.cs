using BObj.Scryfall;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Persistence.Schema;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;


namespace MtgDeckBuilderServices
{
    public class BulkDataLoaderService
    {
        private readonly IMemoryCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly MtgCustomDecksBuilderContext _masterContext;

        public BulkDataLoaderService(IMemoryCache cache, IHttpClientFactory httpClientFactory, MtgCustomDecksBuilderContext masterContext)
        {
            _cache = cache;
            _httpClientFactory = httpClientFactory;
            _masterContext = masterContext;
        }
        public async Task LoadBulkDataAsync()
        {
            string bulkDataUrl = "https://api.scryfall.com/bulk-data";

            using (HttpClient client = _httpClientFactory.CreateClient())
            {
                SetDefaultRequestHeaders(client);

                try
                {
                    HttpResponseMessage response = await client.GetAsync(bulkDataUrl);
                    response.EnsureSuccessStatusCode();

                    string responseBody = await DecompressResponseAsync(response.Content);
                    JObject bulkData = JObject.Parse(responseBody);

                    var defaultCardsData = bulkData["data"].FirstOrDefault(d => d["type"].ToString() == "all_cards");
                    if (defaultCardsData != null)
                    {
                        string downloadUrl = defaultCardsData["download_uri"].ToString();

                        HttpResponseMessage bulkDataResponse = await client.GetAsync(downloadUrl);
                        bulkDataResponse.EnsureSuccessStatusCode();

                        using var decompressed = await GetDecompressedCardResponseStreamAsync(bulkDataResponse.Content);
                        using var reader = new StreamReader(decompressed);
                        using var jsonReader = new JsonTextReader(reader);

                        var cards = new List<ScryfallCardDto>();
                        var serializer = new JsonSerializer();
                        int currentCard = 0;
                        while (await jsonReader.ReadAsync())
                        {
                            currentCard++;
                            if (jsonReader.TokenType == JsonToken.StartObject)
                            {
                                var card = serializer.Deserialize<ScryfallCardDto>(jsonReader);
                                cards.Add(card);

                                var existCard = _masterContext.ScryfallCards
                                                        .Include(x => x.ScryfallCardImageUris)
                                                        .Include(x => x.ScryfallCardLegalities)
                                                        .Include(x => x.ScryfallCardPrices)
                                                        .Include(x => x.ScryfallCardPurchaseUris)
                                                        .Include(x => x.ScryfallCardRelatedUris)
                                                        .FirstOrDefault(x => x.Id == card.Id);


                                if (existCard == null)
                                {
                                    var dlCard = card.ToSchema();
                                    _masterContext.ScryfallCards.Add(dlCard);
                                    _masterContext.SaveChanges();
                                }
                                else
                                {
                                    var existDto = new ScryfallCardDto(existCard);
                                    string dlSerialized = JsonConvert.SerializeObject(card);
                                    string existSerialized = JsonConvert.SerializeObject(existDto);

                                    string dlHash = ComputeSha256Hash(dlSerialized);
                                    string existHash = ComputeSha256Hash(existSerialized);

                                    if (dlHash != existHash)
                                    {
                                        var updated = card.ToSchema(existCard.ScryfallCardPk);

                                        var cardChangeReport = ScryfallCardDto.CompareChanges(existDto, card);
                                        // 1. Main card
                                        if (cardChangeReport.MainCardChanged)
                                            ApplyChanges(existCard, updated, _masterContext);
                                            //_masterContext.Entry(existCard).CurrentValues.SetValues(updated);

                                        // 2. Child entities (single-item lists)
                                        if(cardChangeReport.ImageUrisChanged)
                                            ApplyChanges(existCard.ScryfallCardImageUris.First(), updated.ScryfallCardImageUris.First(), _masterContext);
                                            //_masterContext.Entry(existCard.ScryfallCardImageUris.FirstOrDefault()).CurrentValues.SetValues(updated.ScryfallCardImageUris.FirstOrDefault());
                                        if(cardChangeReport.LegalitiesChanged)
                                            ApplyChanges(existCard.ScryfallCardLegalities.First(), updated.ScryfallCardLegalities.First(), _masterContext);
                                            //_masterContext.Entry(existCard.ScryfallCardLegalities.FirstOrDefault()).CurrentValues.SetValues(updated.ScryfallCardLegalities.FirstOrDefault());
                                        //if(cardChangeReport.PricesChanged)
                                        //    _masterContext.Entry(existCard.ScryfallCardPrices.FirstOrDefault()).CurrentValues.SetValues(updated.ScryfallCardPrices.FirstOrDefault());
                                        if(cardChangeReport.PurchaseUrisChanged)
                                            ApplyChanges(existCard.ScryfallCardPurchaseUris.First(), updated.ScryfallCardPurchaseUris.First(), _masterContext);
                                            //_masterContext.Entry(existCard.ScryfallCardPurchaseUris.FirstOrDefault()).CurrentValues.SetValues(updated.ScryfallCardPurchaseUris.FirstOrDefault());
                                        if(cardChangeReport.RelatedUrisChanged)
                                            ApplyChanges(existCard.ScryfallCardRelatedUris.First(), updated.ScryfallCardRelatedUris.First(), _masterContext);
                                            //_masterContext.Entry(existCard.ScryfallCardRelatedUris.FirstOrDefault()).CurrentValues.SetValues(updated.ScryfallCardRelatedUris.FirstOrDefault());

                                        // 3. Save
                                        _masterContext.SaveChanges();

                                        //_masterContext.Entry(existCard).CurrentValues.SetValues(dlCard);
                                    }
                                }
                                // Process, cache, index, or buffer — without blowing memory
                            }
                        }

                        // Cache the card data
                        _cache.Set("CardData", cards);
                        Console.WriteLine("Bulk card data loaded into cache.");
                    }
                    else
                    {
                        Console.WriteLine("Default cards bulk data not found.");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"An error occurred: {ex.Message}");
                }
            }
        }

        internal class BulkState { public DateTime NextRun { get; set; } public int Index { get; set; } }
        public async Task LoadBulkDataAsync3()
        {
            string bulkDataFile = "currentScryfallCardBulk.json";
            string stateFile = "currentScryfallCardBulk.state.json";
            int batchSize = 500;
            DateTime now = DateTime.UtcNow;

            // State structure

            // Load state
            BulkState state = new BulkState { NextRun = DateTime.MinValue, Index = 0 };
            if (File.Exists(stateFile))
            {
                try
                {
                    var stateJson = await File.ReadAllTextAsync(stateFile);
                    state = JsonConvert.DeserializeObject<BulkState>(stateJson) ?? state;
                }
                catch
                {
                    // If state file is corrupt, start fresh
                    state = new BulkState { NextRun = DateTime.MinValue, Index = 0 };
                }
            }

            // Download if next run date reached or file missing
            if (!File.Exists(bulkDataFile) || now >= state.NextRun)
            {
                string bulkDataUrl = "https://api.scryfall.com/bulk-data";
                using (HttpClient client = _httpClientFactory.CreateClient())
                {
                    SetDefaultRequestHeaders(client);

                    HttpResponseMessage response = await client.GetAsync(bulkDataUrl);
                    response.EnsureSuccessStatusCode();

                    string responseBody = await DecompressResponseAsync(response.Content);
                    JObject bulkData = JObject.Parse(responseBody);

                    var defaultCardsData = bulkData["data"].FirstOrDefault(d => d["type"].ToString() == "all_cards");
                    if (defaultCardsData != null)
                    {
                        string downloadUrl = defaultCardsData["download_uri"].ToString();
                        HttpResponseMessage bulkDataResponse = await client.GetAsync(downloadUrl);
                        bulkDataResponse.EnsureSuccessStatusCode();

                        using var decompressed = await GetDecompressedCardResponseStreamAsync(bulkDataResponse.Content);
                        using var reader = new StreamReader(decompressed);
                        using var writer = new StreamWriter(bulkDataFile, false, Encoding.UTF8);
                        char[] buffer = new char[81920];
                        int read;
                        while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            await writer.WriteAsync(buffer, 0, read);
                        }
                        await writer.FlushAsync();

                        // Reset index and set next run date (e.g., 24 hours from now)
                        state.Index = 0;
                        state.NextRun = now.AddDays(7);
                        await File.WriteAllTextAsync(stateFile, JsonConvert.SerializeObject(state));
                    }
                    else
                    {
                        Console.WriteLine("Default cards bulk data not found.");
                        return;
                    }
                }
            }

            // Streaming and batch processing
            using var fileStream = File.OpenRead(bulkDataFile);
            using var streamReader = new StreamReader(fileStream, Encoding.UTF8);
            using var jsonReader = new JsonTextReader(streamReader);

            var serializer = new JsonSerializer();
            var batch = new List<ScryfallCardDto>(batchSize);
            int currentIndex = 0;

            try
            {
                while (await jsonReader.ReadAsync())
                {
                    if (jsonReader.TokenType == JsonToken.StartObject)
                    {
                        currentIndex++;
                        if (currentIndex <= state.Index)
                        //{
                        //    serializer.Deserialize<ScryfallCardDto>(jsonReader);
                            continue;
                        //}

                        var card = serializer.Deserialize<ScryfallCardDto>(jsonReader);
                        batch.Add(card);

                        if (batch.Count == batchSize)
                        {
                            var batchIds = batch.Select(cardDto => cardDto.Id).ToList();
                            var existingCards = _masterContext.ScryfallCards
                                .Where(x => batchIds.Contains(x.Id))
                                .Include(x => x.ScryfallCardImageUris)
                                .Include(x => x.ScryfallCardLegalities)
                                .Include(x => x.ScryfallCardPrices)
                                .Include(x => x.ScryfallCardPurchaseUris)
                                .Include(x => x.ScryfallCardRelatedUris)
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
                                string dlSerialized = JsonConvert.SerializeObject(incomingDto);
                                string existSerialized = JsonConvert.SerializeObject(existDto);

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
                                }
                            }

                            // Save changes for both inserts and updates
                            if (insertList.Count > 0 || updateList.Count > 0)
                            {
                                _masterContext.SaveChanges();
                                _masterContext.ChangeTracker.Clear();
                            }

                            // Save state after each batch
                            state.Index = currentIndex;
                            await File.WriteAllTextAsync(stateFile, JsonConvert.SerializeObject(state));
                            batch.Clear();
                        }
                    }
                }

                // Process any remaining cards
                if (batch.Count > 0)
                {
                    var batchIds = batch.Select(cardDto => cardDto.Id).ToList();
                    var existingCards = _masterContext.ScryfallCards
                        .Where(x => batchIds.Contains(x.Id))
                        .Include(x => x.ScryfallCardImageUris)
                        .Include(x => x.ScryfallCardLegalities)
                        .Include(x => x.ScryfallCardPrices)
                        .Include(x => x.ScryfallCardPurchaseUris)
                        .Include(x => x.ScryfallCardRelatedUris)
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
                        string dlSerialized = JsonConvert.SerializeObject(incomingDto);
                        string existSerialized = JsonConvert.SerializeObject(existDto);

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
                        }
                    }

                    _masterContext.SaveChanges();
                    _masterContext.ChangeTracker.Clear();
                    state.Index = currentIndex;
                    await File.WriteAllTextAsync(stateFile, JsonConvert.SerializeObject(state));
                }
            }
            catch (Exception ex)
            {
                // Save state on error
                state.Index = currentIndex;
                await File.WriteAllTextAsync(stateFile, JsonConvert.SerializeObject(state));
                throw;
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



        private static string ComputeSha256Hash(string rawJson)
        {
            using var sha256 = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(rawJson);
            var hashBytes = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }

        private async Task<Stream> GetDecompressedCardResponseStreamAsync(HttpContent content)
        {
            var stream = await content.ReadAsStreamAsync();
            var encoding = string.Join(",", content.Headers.ContentEncoding);

            return encoding.Contains("gzip") ? new GZipStream(stream, CompressionMode.Decompress)
                 : encoding.Contains("deflate") ? new DeflateStream(stream, CompressionMode.Decompress)
                 : encoding.Contains("br") ? new BrotliStream(stream, CompressionMode.Decompress)
                 : throw new NotSupportedException($"Encoding '{encoding}' is not supported.");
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
    }
}
