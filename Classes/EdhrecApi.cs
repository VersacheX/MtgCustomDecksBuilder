using BObj.Dto;
using HtmlAgilityPack;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Net;

namespace Bobj
{
    public static class EdhrecApi
    {
        public static async Task<EdhrecDto> SourceEdhRecData(EdhrecSearchCriteria criteria, IMemoryCache cache)
        {
            var cardsAlreadyInDeck = criteria.MtgCards?.Select(x => x.Name).ToArray() ?? Array.Empty<string>();
            string commander = criteria.CommanderName.ToLower();
            if (commander.Contains(" // "))
                commander = commander.Substring(0, commander.IndexOf(" // "));


            string commander2 = string.Empty;
            if (!string.IsNullOrWhiteSpace(criteria.CommanderName2))
            {
                commander2 = criteria.CommanderName2.ToLower();
                if (commander2.Contains(" // "))
                    commander2 = commander2.Substring(0, commander2.IndexOf(" // "));

                commander2 = "-" + commander2.Replace(" ", "-").Replace(",", "");
            }


            // Base URL and fixed parts
            var baseUrl = $"https://edhrec.com/commanders/{commander.ToLower().Replace(" ", "-").Replace(",", "")}{commander2}";
            string[] nodeIds = EdhrecDto.EDHREC_NODE.Keys.ToArray();
            var url = baseUrl;// + queryParameter;

            using (HttpClient client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                try
                {
                    HttpResponseMessage response = await client.GetAsync(url);
                    response.EnsureSuccessStatusCode();
                    string responseBody = await response.Content.ReadAsStringAsync();

                    HtmlDocument document = new HtmlDocument();
                    document.LoadHtml(responseBody);

                    EdhrecDto dto = InitializeEdhrecDto();

                    ExtractCardNames(document, nodeIds, dto);

                    var almostIncludedCardNames = dto.EdhrecCardGroupLists.SelectMany(group => group.Value).Distinct().ToList();
                    cardsAlreadyInDeck = criteria.MtgCards?.Select(x => x.Name).ToArray() ?? Array.Empty<string>();

                    var resValue = PopulateMtgCardLists(dto, cache, criteria.Homebrew, almostIncludedCardNames, cardsAlreadyInDeck);
                    return resValue;

                }
                catch (HttpRequestException e)
                {
                    throw new Exception(e.Message);
                }
                catch (TaskCanceledException e)
                {
                    throw new Exception("Request timed out.");
                }
                catch (Exception e)
                {
                    throw new Exception("An unexpected error occurred.");
                }
            }

        }

        private static void ExtractCardNames(HtmlDocument document, string[] nodeIds, EdhrecDto dto)
        {
            foreach (var nodeId in nodeIds)
            {
                var node = document.GetElementbyId(nodeId);
                if (node != null)
                {
                    var cardNameNodes = node.SelectNodes(".//span[@class='Card_name__Mpa7S']");
                    if (cardNameNodes != null)
                    {
                        foreach (var cardNameNode in cardNameNodes)
                        {
                            string decodedCardName = WebUtility.HtmlDecode(cardNameNode.InnerText);
                            dto.EdhrecCardGroupLists[nodeId].Add(decodedCardName);
                        }
                    }

                    var usageNodes = node.SelectNodes(".//div[contains(@class,'CardLabel_container__3M9Zu')]");
                    if (usageNodes != null)
                    {
                        if (dto.EdhrecPercentInUserDeckLists == null)
                            dto.EdhrecPercentInUserDeckLists = new Dictionary<string, List<string>>();

                        if (dto.EdhrecSynergy == null)
                            dto.EdhrecSynergy = new Dictionary<string, List<string>>();

                        foreach (var usageNode in usageNodes)
                        {
                            // Deck usage percentage
                            string? usagePercent = null;
                            var fractionNode = usageNode.SelectSingleNode(".//span[contains(@class,'CardLabel_fraction__M5RVv')]");
                            if (fractionNode != null)
                            {
                                usagePercent = fractionNode.InnerText;
                                usagePercent = usagePercent.Replace("decks", "decks/");
                                if (usagePercent.Length > 0)
                                    usagePercent = usagePercent.Substring(0, usagePercent.Length - 1);
                                usagePercent = usagePercent.Replace("decks/", "/");
                            }

                            // Synergy percentage
                            double? synergyPercent = null;
                            var synergyNode = usageNode.SelectSingleNode(".//span[contains(@class,'CardLabel_statSmall__m7lzE')]");
                            if (synergyNode != null && synergyNode.InnerText.TrimEnd('%') is string synergyStr &&
                                double.TryParse(synergyStr, out double synergy))
                            {
                                synergyPercent = synergy;
                            }

                            //string usageText = WebUtility.HtmlDecode(usageNode.InnerText);
                            if (!dto.EdhrecPercentInUserDeckLists.ContainsKey(nodeId))                            
                                dto.EdhrecPercentInUserDeckLists[nodeId] = new List<string>();
                            if (!dto.EdhrecSynergy.ContainsKey(nodeId))
                                dto.EdhrecSynergy[nodeId] = new List<string>();

                            if (usagePercent != null)
                                dto.EdhrecPercentInUserDeckLists[nodeId].Add(usagePercent);

                            if (synergyPercent != null)
                                dto.EdhrecSynergy[nodeId].Add(((double)synergyPercent / 100.0).ToString("P"));

                        }
                    }
                }
            }
        }

        private static EdhrecDto PopulateMtgCardLists(EdhrecDto dto, IMemoryCache cache, HomebrewDto homebrew, List<string> almostIncludedCardNames, string[] cardsAlreadyInDeck)
        {
            dto.MtgCardGroupLists = new Dictionary<string, List<MtgCardDto>>();

            if (!cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
            {
                throw new Exception("Cards not in cache!");
            }

            // Filter the cached data based on criteria
            var query = cachedMtgCards.AsQueryable();

            foreach (var group in dto.EdhrecCardGroupLists)
            {
                string lang = "en";
                var mtgCardList = cachedMtgCards
                    .Where(card => card.Lang.ToLower() == lang && group.Value.Contains(card.Name) && almostIncludedCardNames.Contains(card.Name))
                    .GroupBy(card => card.Name)
                    .Select(group => group.First())
                    .AsEnumerable() // Make the collection enumerable
                    .Where(card => !cardsAlreadyInDeck.Contains(card.Name)) // Filter out cards already in deck
                    .Where(card => homebrew?.IsCardLegal(card, cache) ?? true) // Apply IsCardLegal filter
                    .ToList();

                dto.MtgCardGroupLists[group.Key] = mtgCardList;
            }

            return dto;
        }

        private static EdhrecDto InitializeEdhrecDto()
        {
            var list = EdhrecDto.EDHREC_NODE.Keys.ToArray();

            var res = new EdhrecDto
            {
                EdhrecCardGroupLists = new Dictionary<string, List<string>>()
            };

            for (int i = 0; i < list.Length; i++)
                res.EdhrecCardGroupLists.Add(list[i], new List<string>());

            return res;
        }



        public class EdhrecSearchCriteria
        {
            public string? CommanderName { get; set; }
            public string? CommanderName2 { get; set; }
            public HomebrewDto? Homebrew { get; set; }
            public List<MtgCardDto>? MtgCards { get; set; }
        }
    }
}
