using Persistence.Schema;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace ScryfallCrawlService
{
    public class ScryfallSetWorker
    {
        private readonly IServiceProvider _services;
        private readonly MtgCustomDecksBuilderContext _masterContext;
        private readonly IHttpClientFactory _httpClientFactory;

        public ScryfallSetWorker(MtgCustomDecksBuilderContext masterContext, IHttpClientFactory httpClientFactory)
        {
            _masterContext = masterContext;
            _httpClientFactory = httpClientFactory;
        }

        public async Task RunAsync(CancellationToken stoppingToken)
        {
            using var client = _httpClientFactory.CreateClient();
            SetDefaultRequestHeaders(client);

            var response = await client.GetAsync("https://api.scryfall.com/sets", stoppingToken);
            response.EnsureSuccessStatusCode();

            string responseBody;
            var encoding = string.Join(",", response.Content.Headers.ContentEncoding);
            if (!string.IsNullOrEmpty(encoding))
            {
                using var stream = await response.Content.ReadAsStreamAsync(stoppingToken);
                Stream decompressedStream = encoding.Contains("gzip") ? new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress)
                    : encoding.Contains("deflate") ? new System.IO.Compression.DeflateStream(stream, System.IO.Compression.CompressionMode.Decompress)
                    : encoding.Contains("br") ? new System.IO.Compression.BrotliStream(stream, System.IO.Compression.CompressionMode.Decompress)
                    : stream;
                using var reader = new StreamReader(decompressedStream);
                responseBody = await reader.ReadToEndAsync();
            }
            else
            {
                responseBody = await response.Content.ReadAsStringAsync(stoppingToken);
            }

            var root = JsonDocument.Parse(responseBody).RootElement;
            foreach (var set in root.GetProperty("data").EnumerateArray())
            {
                if (stoppingToken.IsCancellationRequested) break;

                var id = set.GetProperty("id").GetGuid();
                var entity = await _masterContext.ScryfallMtgSets.FindAsync(new object[] { id }, stoppingToken) ?? new ScryfallMtgSet { Id = id };
                bool isNew = string.IsNullOrWhiteSpace(entity.Name);
                entity.Code = set.GetProperty("code").GetString();
                entity.Name = set.GetProperty("name").GetString();
                entity.Uri = set.GetProperty("uri").GetString();
                entity.ScryfallUri = set.GetProperty("scryfall_uri").GetString();
                entity.SearchUri = set.GetProperty("search_uri").GetString();
                entity.ReleasedAt = set.TryGetProperty("released_at", out var releasedAt)
                    && releasedAt.ValueKind == JsonValueKind.String
                    && releasedAt.TryGetDateTime(out var releasedAtDate)
                        ? releasedAtDate
                        : (DateTime?)null;
                entity.SetType = set.GetProperty("set_type").GetString();
                entity.CardCount = set.GetProperty("card_count").GetInt32();
                entity.Digital = set.GetProperty("digital").GetBoolean();
                entity.NonFoilOnly = set.GetProperty("nonfoil_only").GetBoolean();
                entity.FoilOnly = set.GetProperty("foil_only").GetBoolean();
                entity.IconSvgUri = set.GetProperty("icon_svg_uri").GetString();
                entity.ParentSetCode = set.TryGetProperty("parent_set_code", out var parentSetCode) ? parentSetCode.GetString() : null;
                entity.TcgPlayerId = set.TryGetProperty("tcgplayer_id", out var tcgId) ? tcgId.GetInt32() : (int?)null;
                entity.BlockCode = set.TryGetProperty("block_code", out var blockCode) ? blockCode.GetString() : null;
                entity.Block = set.TryGetProperty("block", out var block) ? block.GetString() : null;
                entity.LastCrawledAt = DateTime.UtcNow;

                if (isNew)
                    _masterContext.ScryfallMtgSets.Add(entity);
                else
                    _masterContext.Update(entity);
            }
            await _masterContext.SaveChangesAsync(stoppingToken);
        }

        private void SetDefaultRequestHeaders(HttpClient client)
        {
            client.DefaultRequestHeaders.Clear();
            client.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
            client.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate, br");
            client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
            client.DefaultRequestHeaders.Add("Cache-Control", "max-age=0");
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