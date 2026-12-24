using BObj.Dto;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;
using MtgDeckBuilderServices;
using BObj.Criteria;
using System.Text.Json;
//using static Bobj.EdhrecApi;

namespace MtgCustomDecksBuilder.Server.Controllers
{
    [ApiController]
    [Route("[controller]/[action]")]
    [Authorize]
    public class EdhrecController : BaseController
    {
        private readonly MtgCustomDecksBuilderContext _masterContext;
        private readonly IMemoryCache _cache;
        private readonly EdhrecApiService _edhrecService;

        public EdhrecController(MtgCustomDecksBuilderContext masterContext, IMemoryCache cache, EdhrecApiService edhrecService)
        {
            _masterContext = masterContext;
            _cache = cache;
            _edhrecService = edhrecService;
        }

        [HttpPost]
        public async Task<IActionResult> GetSuggestedCardsByCriteria(EdhrecSearchCriteria criteria)
        {
            EdhrecDto dto = await _edhrecService.SourceEdhRecData(criteria);

            var res = new {
                EdhrecNodes = EdhrecDto.EDHREC_NODE.Values.ToArray(),
                Groups = new Dictionary<string, List<MtgCardDto>>()
            };

            foreach (var key in dto.MtgCardGroupLists.Keys)
            {
                var groupName = EdhrecDto.GetDisplayName(key);
                if (!res.Groups.ContainsKey(groupName))
                    res.Groups.Add(groupName, new List<MtgCardDto>());

                var cardNames = dto.EdhrecCardGroupLists != null && dto.EdhrecCardGroupLists.TryGetValue(key, out var names)
                    ? names
                    : new List<string>();

                var includeStats = dto.EdhrecPercentInUserDeckLists != null && dto.EdhrecPercentInUserDeckLists.TryGetValue(key, out var stats)
                    ? stats
                    : new List<string>();

                var synergyStats = dto.EdhrecSynergy != null && dto.EdhrecSynergy.TryGetValue(key, out var synergyValues)
                    ? synergyValues
                    : new List<string>();

                foreach (MtgCardDto card in dto.MtgCardGroupLists[key])
                {
                    var responseCard = CloneCard(card);
                    int index = cardNames.FindIndex(x => x.Equals(card.Name, StringComparison.OrdinalIgnoreCase));

                    string value = index >= 0 && index < includeStats.Count
                        ? includeStats[index]
                        : "0.0%";

                    string synergy = index >= 0 && index < synergyStats.Count
                        ? synergyStats[index]
                        : "0.0%";

                    double synergyPercent = 0.0;
                    if (!string.IsNullOrWhiteSpace(synergy))
                        double.TryParse(synergy.Replace("%", ""), out synergyPercent);

                    responseCard.EdhrecIncludeStats = (value + Environment.NewLine + synergy).Replace("\n", "<br/>");
                    responseCard.SynergyPercent = synergyPercent;

                    res.Groups[groupName].Add(responseCard);
                }

                res.Groups[groupName] = res.Groups[groupName]
                    .OrderByDescending(x => x.SynergyPercent)
                    .ToList();
            }

            return Ok(res);
        }

        private static MtgCardDto CloneCard(MtgCardDto source)
        {
            var serialized = JsonSerializer.Serialize(source);
            return JsonSerializer.Deserialize<MtgCardDto>(serialized) ?? new MtgCardDto();
        }
    }
}