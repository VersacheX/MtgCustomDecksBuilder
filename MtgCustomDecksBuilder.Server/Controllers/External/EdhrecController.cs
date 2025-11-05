using BObj.Dto;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;
using MtgDeckBuilderServices;
using BObj.Criteria;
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

            //List<MtgCardDto> legalCards = new List<MtgCardDto>();
            foreach (var key in dto.MtgCardGroupLists.Keys)
            {
                foreach (MtgCardDto card in dto.MtgCardGroupLists[key])
                {
                    int index = dto.EdhrecCardGroupLists[key].FindIndex(x => x.ToLower() == card.Name.ToLower());
                    string value = dto.EdhrecPercentInUserDeckLists?[key][index] ?? "0.0%";
                    string synergy = dto.EdhrecSynergy?[key][index] ?? "0.0%";

                    double synergyPercent = 0.0;
                    if (synergy != string.Empty)
                        double.TryParse(synergy.Replace("%", ""), out synergyPercent);

                    card.EdhrecIncludeStats = (value+Environment.NewLine + synergy).Replace("\n", "<br/>");
                    card.SynergyPercent = synergyPercent;

                    if (!res.Groups.ContainsKey(EdhrecDto.EDHREC_NODE[key])) res.Groups.Add(EdhrecDto.EDHREC_NODE[key], new List<MtgCardDto>());
                    
                    res.Groups[EdhrecDto.EDHREC_NODE[key]].Add(card);
                }
                if(res.Groups.ContainsKey(EdhrecDto.EDHREC_NODE[key]))
                    res.Groups[EdhrecDto.EDHREC_NODE[key]] = res.Groups[EdhrecDto.EDHREC_NODE[key]].OrderByDescending(x => x.SynergyPercent).ToList();
                else 
                    res.Groups.Add(EdhrecDto.EDHREC_NODE[key], new List<MtgCardDto>());

            }

            return Ok(res);
        }
    }
}