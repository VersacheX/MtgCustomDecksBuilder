using BObj.Criteria;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MtgDeckBuilderServices;

namespace MtgCustomDecksBuilder.Server.Controllers
{
    [ApiController]
    [Route("[controller]/[action]")]
    [Authorize]
    public class SpellbookController : BaseController
    {
        private readonly SpellBookApiService _spellBookApiService;

        public SpellbookController(SpellBookApiService spellBookApiService)
        {
            _spellBookApiService = spellBookApiService;
        }

        [HttpPost]
        public async Task<IActionResult> GetIncludedCombos(SpellbookSearchCriteria criteria)
        {
            var resultList = await _spellBookApiService.GetIncludedCombosAsync(criteria);
            return Ok(resultList);
        }

        [HttpPost]
        public async Task<IActionResult> GetSuggestedCardsByCriteria(SpellbookSearchCriteria criteria)
        {
            var returnData = await _spellBookApiService.GetSuggestedCardsByCriteriaAsync(criteria);
            return Ok(returnData);
        }
    }

}
