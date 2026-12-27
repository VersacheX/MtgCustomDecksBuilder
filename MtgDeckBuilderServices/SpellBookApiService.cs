using BObj.Criteria;
using BObj.Dto;
using BObj.Spellbook;
using Microsoft.Extensions.Caching.Memory;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace MtgDeckBuilderServices
{
    public class SpellBookApiService
    {
        private readonly IMemoryCache _cache;

        public SpellBookApiService(IMemoryCache cache)
        {
            _cache = cache;
        }

        public async Task<List<ComboDto>> GetIncludedCombosAsync(SpellbookSearchCriteria criteria)
        {
            var cardsAlreadyInDeck = criteria.MtgCards.Select(x => new { card = x.Name, quantity = 1 }).ToArray();
            using var client = new HttpClient();
            AddSpellbookHeaders(client);

            var jsonData = new { commanders = new object[] { }, main = cardsAlreadyInDeck };
            string jsonString = JsonSerializer.Serialize(jsonData);
            var content = new StringContent(jsonString, Encoding.UTF8, "application/json");
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            var response = await client.PostAsync("https://backend.commanderspellbook.com/find-my-combos", content);
            var responseString = await response.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(responseString);
            var includedArray = doc.RootElement.GetProperty("results").GetProperty("included");
            var includedList = JsonSerializer.Deserialize<List<Included>>(includedArray.GetRawText());

            if (includedList == null)
                throw new Exception("Failed to parse the included array.");

            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                throw new Exception("Cards not in cache!");

            string lang = "en";
            return includedList.Select(include => new ComboDto
            {
                IncludeId = include.Id,
                Cards = cachedMtgCards
                    .Where(card => card.Lang.ToLower() == lang && include.Uses.Any(use => use.Card.Name == card.Name))
                    .GroupBy(card => card.Name)
                    .Select(group => group.First())
                    .ToList()
            }).OrderBy(combo => combo.Cards.Count).ToList();
        }

        public async Task<List<ComboDto>> GetSuggestedCardsByCriteriaAsync(SpellbookSearchCriteria criteria)
        {
            var cardsAlreadyInDeck = criteria.MtgCards.Select(x => new { card = x.Name, quantity = 1 }).ToArray();
            var cardNamesInDeck = cardsAlreadyInDeck.Select(x => x.card).ToList();

            using var client = new HttpClient();
            AddSpellbookHeaders(client);

            var jsonData = new { commanders = new object[] { }, main = cardsAlreadyInDeck };
            string jsonString = JsonSerializer.Serialize(jsonData);
            var content = new StringContent(jsonString, Encoding.UTF8, "application/json");
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            var response = await client.PostAsync("https://backend.commanderspellbook.com/find-my-combos", content);
            var responseString = await response.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(responseString);
            var almostIncludedArray = doc.RootElement.GetProperty("results").GetProperty("almostIncluded");
            var almostIncludedList = JsonSerializer.Deserialize<List<Included>>(almostIncludedArray.GetRawText());

            if (almostIncludedList == null)
                throw new Exception("Failed to parse the almost Included array.");

            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                throw new Exception("Cards not in cache!");

            string lang = "en";
            var almostIncludedCardNames = almostIncludedList
                .SelectMany(included => included.Uses.Select(use => use.Card.Name))
                .Distinct()
                .ToList();

            var distinctMtgCards = cachedMtgCards
                .Where(card => card.Lang.ToLower() == lang && almostIncludedCardNames.Contains(card.Name))
                .GroupBy(card => card.Name)
                .Select(group => group.First())
                .ToList();

            List<MtgCardDto> legalCards = distinctMtgCards
                .Where(card => !cardNamesInDeck.Contains(card.Name))
                .ToList();

            if (criteria.Homebrew != null)
                legalCards = legalCards
                    .Where(card => criteria.Homebrew.IsCardLegal(card, _cache))
                    .ToList();

            legalCards.AddRange(criteria.MtgCards);

            var returnData = new List<ComboDto>();
            foreach (var included in almostIncludedList)
            {
                if (included.Uses != null && included.Uses.All(use => legalCards.Any(card => card.Name == use.Card.Name)))
                {
                    var cardList = included.Uses
                        .Select(use => legalCards.First(card => card.Name == use.Card.Name))
                        .ToList();

                    returnData.Add(new ComboDto
                    {
                        IncludeId = included.Id,
                        Cards = cardList
                    });
                }
            }

            return returnData.OrderBy(combo => combo.Cards.Count).ToList();
        }

        private static void AddSpellbookHeaders(HttpClient client)
        {
            client.DefaultRequestHeaders.Add("accept", "application/json");
            client.DefaultRequestHeaders.Add("accept-language", "en-US,en;q=0.9");
            client.DefaultRequestHeaders.Add("origin", "https://commanderspellbook.com");
            client.DefaultRequestHeaders.Add("priority", "u=1, i");
            client.DefaultRequestHeaders.Add("referer", "https://commanderspellbook.com/");
            client.DefaultRequestHeaders.Add("sec-ch-ua", "\"Not)A;Brand\";v=\"99\", \"Microsoft Edge\";v=\"127\", \"Chromium\";v=\"127\"");
            client.DefaultRequestHeaders.Add("sec-ch-ua-mobile", "?0");
            client.DefaultRequestHeaders.Add("sec-ch-ua-platform", "\"Windows\"");
            client.DefaultRequestHeaders.Add("sec-fetch-dest", "empty");
            client.DefaultRequestHeaders.Add("sec-fetch-mode", "cors");
            client.DefaultRequestHeaders.Add("sec-fetch-site", "same-site");
            client.DefaultRequestHeaders.Add("user-agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/127.0.0.0 Safari/537.36 Edg/127.0.0.0");
        }
    }
}