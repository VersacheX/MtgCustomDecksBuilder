using BObj.Dto;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Persistence.Schema;
using System.Data;

namespace MtgCustomDecksBuilder.Server.Controllers
{
    [ApiController]
    [Route("[controller]/[action]")]
    [Authorize]
    public class MtgSetController : BaseController
    {
        private readonly MtgCustomDecksBuilderContext _masterContext;

        public MtgSetController(MtgCustomDecksBuilderContext masterContext)
        {
            _masterContext = masterContext;
        }

        [HttpPost]
        public async Task<IActionResult> GetMtgSetsByCriteria(MtgSetSearchCriteria criteria)
        {
            List<ScryfallMtgSet> resultSet = new List<ScryfallMtgSet>();


            resultSet = _masterContext.ScryfallMtgSets.Where(x =>

                (!string.IsNullOrWhiteSpace(criteria.SetName) ? x.Name.Contains(criteria.SetName) : true)
                && (criteria.FromDate != null ? x.ReleasedAt >= criteria.FromDate : true)
                && (criteria.ToDate != null ? x.ReleasedAt <= criteria.ToDate : true)
                && (criteria.PaperOnly == true ? x.Digital == false : true)
                && (!string.IsNullOrWhiteSpace(criteria.SetType) ? x.SetType.Contains(criteria.SetType) : true)
                && (criteria.SetFromDate != null ? x.ReleasedAt >= criteria.SetFromDate : true)
                && (criteria.SetToDate != null ? x.ReleasedAt <= criteria.SetToDate : true)
                ).ToList();

            return Ok(resultSet.Select(set=> new ScryfallSetDto(set)));
        }

        [HttpGet]
        public async Task<IActionResult> GetMtgSetTypes()
        {
            return Ok(_masterContext.MtgSetTypes.ToList());
        }
    }

    public class MtgSetSearchCriteria
    {
        public string? CmcTo { get; set; }
        public string? Name { get; set; }
        public string? SetName { get; set; }
        public string? SetCode { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? SetType { get; set; }
        public bool? PaperOnly { get; set; }

        public DateTime? SetFromDate { get; set; }
        public DateTime? SetToDate { get; set; }
    }

}
