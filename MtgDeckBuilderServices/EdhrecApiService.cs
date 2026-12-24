using BObj.Criteria;
using BObj.Dto;
using HtmlAgilityPack;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Net;
using System.Text.RegularExpressions;

namespace MtgDeckBuilderServices
{
    public class EdhrecApiService
    {
        private readonly IMemoryCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;

        public EdhrecApiService(IMemoryCache cache, IHttpClientFactory httpClientFactory)
        {
            _cache = cache;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<EdhrecDto> SourceEdhRecData(EdhrecSearchCriteria criteria)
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

            using (HttpClient client = _httpClientFactory.CreateClient())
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

                    var resValue = PopulateMtgCardLists(dto, criteria.Homebrew, almostIncludedCardNames, cardsAlreadyInDeck);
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

        private void ExtractCardNames(HtmlDocument document, string[] nodeIds, EdhrecDto dto)
        {
            dto.EdhrecPercentInUserDeckLists ??= new Dictionary<string, List<string>>();
            dto.EdhrecSynergy ??= new Dictionary<string, List<string>>();

            foreach (var nodeId in nodeIds)
            {
                var sectionNode = FindSectionNode(document, nodeId);
                if (sectionNode == null)
                    continue;

                var cardRecNodes = sectionNode.SelectNodes(".//li[contains(@class,'ZnARQW_rec')]")
                    ?? sectionNode.SelectNodes(".//li");

                if (cardRecNodes == null)
                    continue;

                foreach (var cardRecNode in cardRecNodes)
                {
                    string? cardName = ExtractCardName(cardRecNode);
                    if (string.IsNullOrWhiteSpace(cardName))
                        continue;

                    dto.EdhrecCardGroupLists[nodeId].Add(cardName);

                    var statNodes = cardRecNode.SelectNodes(".//*[contains(@class,'yIA20q_item')]");
                    if (statNodes != null)
                    {
                        if (!dto.EdhrecPercentInUserDeckLists.ContainsKey(nodeId))
                            dto.EdhrecPercentInUserDeckLists[nodeId] = new List<string>();
                        if (!dto.EdhrecSynergy.ContainsKey(nodeId))
                            dto.EdhrecSynergy[nodeId] = new List<string>();

                        string inclusionValue = "0.0%";
                        string synergyValue = "0.0%";
                        string? liftValue = null;

                        foreach (var statNode in statNodes)
                        {
                            var labelNode = statNode.SelectSingleNode(".//*[contains(@class,'ZoUf7q_label')]");
                            var valueNode = statNode.SelectSingleNode(".//*[contains(@class,'ZoUf7q_value')]");
                            if (labelNode == null || valueNode == null)
                                continue;

                            var label = NormalizeWhitespace(labelNode.InnerText);
                            var value = NormalizeWhitespace(valueNode.InnerText);

                            if (label.Equals("Inclusion", StringComparison.OrdinalIgnoreCase))
                                inclusionValue = value;
                            else if (label.Equals("Lift", StringComparison.OrdinalIgnoreCase))
                                liftValue = value;
                        }

                        if (!string.IsNullOrWhiteSpace(liftValue) && TryParseFirstNumber(liftValue, out var liftNumber))
                            synergyValue = (liftNumber / 100.0).ToString("P");

                        dto.EdhrecPercentInUserDeckLists[nodeId].Add(inclusionValue);
                        dto.EdhrecSynergy[nodeId].Add(synergyValue);
                    }
                    else
                    {
                        // Backward compatibility with older EDHREC markup.
                        var usageNodes = cardRecNode.SelectNodes(".//div[contains(@class,'CardLabel_container__3M9Zu')]");
                        string inclusionValue = "0.0%";
                        string synergyValue = "0.0%";
                        if (usageNodes != null)
                        {
                            foreach (var usageNode in usageNodes)
                            {
                                var fractionNode = usageNode.SelectSingleNode(".//span[contains(@class,'CardLabel_fraction__M5RVv')]");
                                if (fractionNode != null)
                                {
                                    var usagePercent = NormalizeWhitespace(fractionNode.InnerText);
                                    if (!string.IsNullOrWhiteSpace(usagePercent))
                                        inclusionValue = usagePercent;
                                }

                                var synergyNode = usageNode.SelectSingleNode(".//span[contains(@class,'CardLabel_statSmall__m7lzE')]");
                                if (synergyNode != null && TryParseFirstNumber(synergyNode.InnerText, out var synergyPercent))
                                    synergyValue = (synergyPercent / 100.0).ToString("P");
                            }
                        }
                        if (!dto.EdhrecPercentInUserDeckLists.ContainsKey(nodeId))
                            dto.EdhrecPercentInUserDeckLists[nodeId] = new List<string>();
                        if (!dto.EdhrecSynergy.ContainsKey(nodeId))
                            dto.EdhrecSynergy[nodeId] = new List<string>();
                        dto.EdhrecPercentInUserDeckLists[nodeId].Add(inclusionValue);
                        dto.EdhrecSynergy[nodeId].Add(synergyValue);
                    }
                }
            }
        }

        private static HtmlNode? FindSectionNode(HtmlDocument document, string nodeId)
        {
            foreach (var sectionId in GetSectionIdCandidates(nodeId))
            {
                var anchor = document.GetElementbyId(sectionId);
                if (anchor == null)
                    continue;

                var sectionNode = anchor.SelectSingleNode("following::div[contains(@class,'ZnARQW_container')][1]");
                if (sectionNode != null)
                    return sectionNode;
            }

            return null;
        }

        private static IEnumerable<string> GetSectionIdCandidates(string nodeId)
        {
            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var sectionId in EdhrecDto.GetSectionIds(nodeId))
                candidates.Add(sectionId);

            if (EdhrecDto.EDHREC_NODE.TryGetValue(nodeId, out var displayName) && !string.IsNullOrWhiteSpace(displayName))
                candidates.Add(ToKebabCase(displayName));

            candidates.Add(nodeId);
            candidates.Add(ToKebabCase(nodeId));

            return candidates;
        }

        private static string? ExtractCardName(HtmlNode cardRecNode)
        {
            var nameNode = cardRecNode.SelectSingleNode(".//div[contains(@class,'wz3HWa_cardFront')]//span[contains(@class,'name')]")
                ?? cardRecNode.SelectSingleNode(".//a[starts-with(@href, '/cards/')][1]//span[contains(@class,'name')]")
                ?? cardRecNode.SelectSingleNode(".//button[contains(@class,'wz3HWa_name')]");

            if (nameNode == null)
                return null;

            var decoded = WebUtility.HtmlDecode(NormalizeWhitespace(nameNode.InnerText));
            return string.IsNullOrWhiteSpace(decoded) ? null : decoded;
        }

        private static string ToKebabCase(string value)
        {
            return NormalizeWhitespace(value)
                .ToLowerInvariant()
                .Replace("&", "and")
                .Replace("'", "")
                .Replace(",", "")
                .Replace("/", "-")
                .Replace(" ", "-");
        }

        private static string NormalizeWhitespace(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return Regex.Replace(value, "\\s+", " ").Trim();
        }

        private static bool TryParseFirstNumber(string? value, out double number)
        {
            number = 0;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var match = Regex.Match(value, @"-?\d+(?:[\.,]\d+)?");
            if (!match.Success)
                return false;

            var parsedValue = match.Value.Replace(',', '.');
            return double.TryParse(parsedValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number);
        }

        private EdhrecDto PopulateMtgCardLists(EdhrecDto dto, HomebrewDto homebrew, List<string> almostIncludedCardNames, string[] cardsAlreadyInDeck)
        {
            dto.MtgCardGroupLists = new Dictionary<string, List<MtgCardDto>>();

            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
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
                    .Where(card => homebrew?.IsCardLegal(card, _cache) ?? true) // Apply IsCardLegal filter
                    .ToList();

                dto.MtgCardGroupLists[group.Key] = mtgCardList;
            }

            return dto;
        }

        private EdhrecDto InitializeEdhrecDto()
        {
            var list = EdhrecDto.EDHREC_NODE.Keys.ToArray();

            var res = new EdhrecDto
            {
                EdhrecCardGroupLists = new Dictionary<string, List<string>>(),
                EdhrecPercentInUserDeckLists = new Dictionary<string, List<string>>(),
                EdhrecSynergy = new Dictionary<string, List<string>>()
            };

            for (int i = 0; i < list.Length; i++)
            {
                res.EdhrecCardGroupLists.Add(list[i], new List<string>());
                res.EdhrecPercentInUserDeckLists.Add(list[i], new List<string>());
                res.EdhrecSynergy.Add(list[i], new List<string>());
            }

            return res;
        }
    }
}
