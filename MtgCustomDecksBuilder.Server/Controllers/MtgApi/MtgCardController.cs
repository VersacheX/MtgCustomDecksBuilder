using BObj.Dto;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;
using System.Data;
using System.Text.RegularExpressions;

namespace MtgCustomDecksBuilder.Server.Controllers
{
    [ApiController]
    [Route("[controller]/[action]")]
    [Authorize]
    public class MtgCardController : BaseController
    {
        private readonly MtgCustomDecksBuilderContext _masterContext;
        private readonly IMemoryCache _cache;

        public MtgCardController(MtgCustomDecksBuilderContext masterContext, IMemoryCache cache)
        {
            _masterContext = masterContext;
            _cache = cache;
        }

        //[HttpPost]
        //public async Task<IActionResult> GetMtgCardsByCriteria_old(MtgCardSearchCriteria criteria)
        //{
        //    List<MtgCardDto> resultList = new List<MtgCardDto>();

        //    try
        //    {
        //        // Retrieve cached data
        //        if (!_cache.TryGetValue("MtgCardsCache", out List<MtgCard> cachedMtgCards))
        //        {
        //            return BadRequest("Cache not found");
        //        }

        //        var predicate = BuildPredicate_old(criteria);
        //        var query = cachedMtgCards.AsQueryable();
        //        query = query.Where(predicate);
        //        query = query.Where(x => (criteria.Homebrew != null ? criteria.Homebrew.IsCardLegal(x, _cache) : true));

        //        var ignoredNames = criteria.IgnoredCardList?.Select(card => card.Name.ToLower()).ToList();
        //        if (ignoredNames != null && ignoredNames.Any())
        //        {
        //            query = query.Where(card => !ignoredNames.Contains(card.Name.ToLower()));
        //        }


        //        if (criteria.ColorIdentity?.Length > 0)
        //        {
        //            var legalIdentitiesSet = new HashSet<string>(criteria.ColorIdentity);

        //            // Preprocess the cards to create a list of sets for ColorIdentity
        //            var preprocessedCards = query.ToList().Select(card => new
        //            {
        //                Card = card,
        //                ColorIdentitySet = new HashSet<string>(card.ColorIdentity.Split(','))
        //            }).ToList();

        //            // Filter the preprocessed cards
        //            var filteredCards = preprocessedCards
        //                .Where(pc => pc.ColorIdentitySet.All(cardColor => cardColor == string.Empty || legalIdentitiesSet.Contains(cardColor)))
        //                .Select(pc => pc.Card)
        //                .ToList();

        //            // Filter the original query based on the filtered cards
        //            query = query.Where(card => filteredCards.Contains(card));
        //        }
        //        else
        //            query = query.Where(card => string.IsNullOrWhiteSpace(card.ColorIdentity));


        //        resultList = query.GroupBy(x => x.Name)
        //        .Select(x => x.FirstOrDefault())
        //        .Distinct()
        //        .Take(5000)
        //        .Select(x => MtgCardDto.FromEntity(x, _cache))
        //        .ToList();
        //    }
        //    catch (Exception ex)
        //    {
        //        return BadRequest(ex.Message);
        //    }

        //    return Ok(resultList);
        //}

        //private static Expression<Func<MtgCard, bool>> BuildPredicate_old(MtgCardSearchCriteria criteria)
        //{
        //    var predicate = PredicateBuilder.New<MtgCard>(true);

        //    if (!string.IsNullOrWhiteSpace(criteria.Name))
        //    {
        //        predicate = predicate.And(x => x.Name.ToLower().Contains(criteria.Name.ToLower()));
        //    }

        //    if (!string.IsNullOrWhiteSpace(criteria.SetType))
        //    {
        //        predicate = predicate.And(x => x.MtgCardSets.Any(y => y.MtgSetFkNavigation.Type == criteria.SetType && y.MtgSetFkNavigation.Code == x.Set));
        //    }

        //    if (criteria.SetFromDate != null)
        //    {
        //        predicate = predicate.And(x => x.MtgCardSets.Any(y => y.MtgSetFkNavigation.ReleaseDate >= criteria.SetFromDate && y.MtgSetFkNavigation.Code == x.Set));
        //    }

        //    if (criteria.SetToDate != null)
        //    {
        //        predicate = predicate.And(x => x.MtgCardSets.Any(y => y.MtgSetFkNavigation.ReleaseDate <= criteria.SetToDate && y.MtgSetFkNavigation.Code == x.Set));
        //    }

        //    if (criteria.Legality != null)
        //    {
        //        predicate = predicate.And(x => x.MtgCardLegalities.Any(y => y.Format == criteria.Legality && (y.Legality == "Legal" || y.Legality == "Restricted")));
        //    }

        //    if (!string.IsNullOrWhiteSpace(criteria.Text))
        //    {
        //        var textQueries = Regex.Matches(criteria.Text, @"[\""].+?[\""]|[^ ]+")
        //                               .Cast<Match>()
        //                               .Select(m => m.Value.Replace("\"", "").ToLower())
        //                               .ToArray();

        //        foreach (var query in textQueries)
        //        {
        //            predicate = predicate.And(x => x.Text != null && x.Text.ToLower().Contains(query));
        //        }
        //    }

        //    if (!string.IsNullOrWhiteSpace(criteria.IgnoreText))
        //    {
        //        var textQueries = Regex.Matches(criteria.IgnoreText, @"[\""].+?[\""]|[^ ]+")
        //                               .Cast<Match>()
        //                               .Select(m => m.Value.Replace("\"", "").ToLower())
        //                               .ToArray();

        //        foreach (var query in textQueries)
        //        {
        //            predicate = predicate.And(x => string.IsNullOrWhiteSpace(x.Text) || (!string.IsNullOrWhiteSpace(x.Text) && !x.Text.ToLower().Contains(query)));
        //        }
        //    }

        //    if (!string.IsNullOrWhiteSpace(criteria.CardType))
        //    {
        //        var textQueries = Regex.Matches(criteria.CardType, @"[\""].+?[\""]|[^ ]+")
        //                               .Cast<Match>()
        //                               .Select(m => m.Value.Replace("\"", "").ToLower())
        //                               .ToArray();

        //        foreach (var query in textQueries)
        //        {
        //            predicate = predicate.And(x => x.Type != null && x.Type.ToLower().Contains(query));
        //        }
        //    }

        //    if (!string.IsNullOrWhiteSpace(criteria.CardSubType))
        //    {
        //        var textQueries = Regex.Matches(criteria.CardSubType, @"[\""].+?[\""]|[^ ]+")
        //                               .Cast<Match>()
        //                               .Select(m => m.Value.Replace("\"", "").ToLower())
        //                               .ToArray();

        //        foreach (var query in textQueries)
        //        {
        //            predicate = predicate.And(x => x.SubTypes != null && x.SubTypes.ToLower().Contains(query));
        //        }
        //    }

        //    if (!string.IsNullOrWhiteSpace(criteria.Color))
        //    {
        //        var textQueries = criteria.Color.Split(" ");

        //        foreach (var query in textQueries)
        //        {
        //            predicate = predicate.And(x => x.ColorIdentity != null && x.ColorIdentity.ToLower().Contains(GetColorCode(query)));
        //        }
        //    }

        //    if (!string.IsNullOrWhiteSpace(criteria.IgnoreColor))
        //    {
        //        var textQueries = criteria.IgnoreColor.Split(" ");

        //        foreach (var query in textQueries)
        //        {
        //            predicate = predicate.And(x => string.IsNullOrWhiteSpace(x.ColorIdentity) || (x.ColorIdentity != null && !x.ColorIdentity.ToLower().Contains(GetColorCode(query))));
        //        }
        //    }

        //    return predicate;
        //}

        [HttpPost]
        public async Task<IActionResult> GetAllLegalCommanders(HomebrewDto? homebrew)
        {
            string lang = "en";
            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                return BadRequest("Cards not in cache!");

            //var testRes = cachedMtgCards.Where(x => x.Lang == "en" &&
            //    x.Name.ToLower().Contains("tevesh")
            //    && CanBeCommander(x)
            //    ).ToList();

            var result = cachedMtgCards
                .Where(x => x.Lang == lang
                    && CanBeCommander(x)
                    && (
                        homebrew != null
                            ? homebrew.IsCardLegal(x, _cache)
                            : (x.MtgCardLegalities != null &&
                                x.MtgCardLegalities.Any(l =>
                                    l.Format != null &&
                                    l.Format.ToLower() == "commander" &&
                                    l.Legality != null &&
                                    l.Legality.ToLower() == "legal"
                                )
                            )
                    )
                )
                .GroupBy(x => x.Name)
                .Select(x => x.First())
                .OrderBy(x=>x.Name)
                .ToList();

            return Ok(result);
        }

        private static bool CanBeCommander(MtgCardDto card)
        {
            if (card == null) return false;

            var types = (card.Types ?? "").ToLower().Split(',').Select(t => t.Trim()).ToList();
            var supertypes = (card.SuperTypes ?? "").ToLower().Split(',').Select(s => s.Trim()).ToList();
            var subtypes = (card.SubTypes ?? "").ToLower().Split(',').Select(s => s.Trim()).ToList();

            //// Legendary Creature
            //if (supertypes.Contains("legendary") && types.Contains("creature"))
            //    return true;

            // Legendary with numeric Power and Toughness
            if (supertypes.Contains("legendary") &&
                (int.TryParse(card.Power, out var power) || card.Power?.IndexOf("*") >= 0) &&
                (int.TryParse(card.Toughness, out var toughness) || card.Power?.IndexOf("*") >= 0))
                return true;

            // Legendary Planeswalker with "can be your commander" in text
            if (supertypes.Contains("legendary") && types.Contains("planeswalker") &&
                !string.IsNullOrWhiteSpace(card.Text) &&
                card.Text.ToLower().Contains("can be your commander"))
                return true;

            if(subtypes.Contains("background"))
                return true;    

            return false;
        }

        private static string GetColorCode(string value)
        {
            switch (value.ToLower())
            {
                case "r":
                case "red":
                case "{r}":
                    return "r";
                case "g":
                case "green":
                case "{g}":
                    return "g";
                case "b":
                case "black":
                case "{b}":
                    return "b";
                case "w":
                case "white":
                case "{w}":
                    return "w";
                case "u":
                case "blue":
                case "{u}":
                    return "u";
            }
            return "";
        }

        [HttpGet]
        public async Task<IActionResult> GetLanguages()
        {
            if (!_cache.TryGetValue("Languages", out List<string> languages))
                return BadRequest("Whoa! All the languages are gone!");

            return Ok(languages);
        }

        [HttpPost]
        public async Task<IActionResult> GetDropdownSuggestions(MtgCardDropDownSearchCriteria criteria)
        {
            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                return BadRequest("Cards not in cache!");

            string lang = "en";
            var query = cachedMtgCards.Where(x => x.Lang?.ToLower() == lang);

            if (!string.IsNullOrWhiteSpace(criteria.Query))
            {
                var tokens = criteria.Query
                    .ToLower()
                    .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                query = query.Where(card =>
                {
                    if (card.Name == null) return false;
                    var name = card.Name.ToLower();
                    int lastIndex = -1;
                    foreach (var token in tokens)
                    {
                        int idx = name.IndexOf(token, lastIndex + 1);
                        if (idx == -1) return false;
                        lastIndex = idx;
                    }
                    return true;
                });
            }

            if (criteria.IgnoredCardList != null && criteria.IgnoredCardList.Any())
            {
                var ignoredNames = criteria.IgnoredCardList.Select(card => card.Name?.ToLower()).ToHashSet();
                query = query.Where(card => !ignoredNames.Contains(card.Name?.ToLower()));
            }

            if (!string.IsNullOrWhiteSpace(criteria.ColorIdentity))
            {
                var legalIdentitiesSet = new HashSet<string>(criteria.ColorIdentity.Split(','));
                query = query.Where(card =>
                    (card.ColorIdentity ?? string.Empty)
                        .Split(',')
                        .All(color => string.IsNullOrWhiteSpace(color) || legalIdentitiesSet.Contains(color))
                );
            }
            else
            {
                query = query.Where(card => string.IsNullOrWhiteSpace(card.ColorIdentity));
            }

            if (criteria.Homebrew != null)
                query = query.Where(card => criteria.Homebrew.IsCardLegal(card, _cache));

            var resultList = query
                .GroupBy(card => card.Name)
                .Select(group => group.First())
                .Take(25)
                .ToList();

            return Ok(resultList);
        }
        

        private bool FilterByColorIdentity(string cardColorIdentity, string[] legalIdentities)
        {
            if (legalIdentities.Length == 0)
            {
                return string.IsNullOrWhiteSpace(cardColorIdentity);
            }

            var identities = cardColorIdentity.Split(',');
            return identities.All(identity => legalIdentities.Contains(identity));
        }

        [HttpPost]
        public async Task<IActionResult> GetMtgCardsByCriteria(MtgCardSearchCriteria criteria)
        {
            List<MtgCardDto> resultList = new List<MtgCardDto>();

            try
            {
                // Retrieve cached data
                if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                {
                    return BadRequest("Cache not found");
                }

                var predicate = BuildPredicate(criteria);
                var query = cachedMtgCards.AsQueryable().Where(predicate);

                query = query.Where(x => (criteria.Homebrew != null ? criteria.Homebrew.IsCardLegal(x, _cache) : true));

                var ignoredNames = criteria.IgnoredCardList?.Select(card => card.Name?.ToLower()).ToList();
                if (ignoredNames != null && ignoredNames.Any())
                {
                    query = query.Where(card => !ignoredNames.Contains(card.Name?.ToLower()));
                }

                if (criteria.ColorIdentity?.Length > 0)
                {
                    var legalIdentitiesSet = new HashSet<string>(criteria.ColorIdentity);

                    var preprocessedCards = query.ToList().Select(card => new
                    {
                        Card = card,
                        ColorIdentitySet = new HashSet<string>((card.ColorIdentity ?? "").Split(','))
                    }).ToList();

                    var filteredCards = preprocessedCards
                        .Where(pc => pc.ColorIdentitySet.All(cardColor => cardColor == string.Empty || legalIdentitiesSet.Contains(cardColor)))
                        .Select(pc => pc.Card)
                        .ToList();

                    query = query.Where(card => filteredCards.Contains(card));
                }
                else
                {
                    query = query.Where(card => string.IsNullOrWhiteSpace(card.ColorIdentity));
                }

                resultList = query.GroupBy(x => x.Name)
                    .Select(x => x.FirstOrDefault())
                    .Distinct()
                    .Take(5000)
                    .ToList();
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }

            return Ok(resultList);
        }

        // New predicate builder for MtgCardDto
        private static Func<MtgCardDto, bool> BuildPredicate(MtgCardSearchCriteria criteria)
        {
            return x =>
            {
                if (!string.IsNullOrWhiteSpace(criteria.Name) && (x.Name == null || !x.Name.ToLower().Contains(criteria.Name.ToLower())))
                    return false;

                if (!string.IsNullOrWhiteSpace(criteria.Language) && (x.Lang == null || !x.Lang.Equals(criteria.Language, StringComparison.OrdinalIgnoreCase)))
                    return false;

                if (!string.IsNullOrWhiteSpace(criteria.SetType) && (x.MtgCardSets == null || !x.MtgCardSets.Any(y => y.SetType == criteria.SetType && y.Code == x.Set)))
                    return false;

                if (criteria.SetFromDate != null && (x.MtgCardSets == null || !x.MtgCardSets.Any(y => y.ReleasedAt >= criteria.SetFromDate && y.Code == x.Set)))
                    return false;

                if (criteria.SetToDate != null && (x.MtgCardSets == null || !x.MtgCardSets.Any(y => y.ReleasedAt <= criteria.SetToDate && y.Code == x.Set)))
                    return false;

                if (criteria.Legality != null && (x.MtgCardLegalities == null || !x.MtgCardLegalities.Any(y => y.Format == criteria.Legality && (y.Legality == "legal" || y.Legality == "restricted"))))
                    return false;

                if (!string.IsNullOrWhiteSpace(criteria.Text))
                {
                    var textQueries = Regex.Matches(criteria.Text, @"[\""].+?[\""]|[^ ]+")
                                           .Cast<Match>()
                                           .Select(m => m.Value.Replace("\"", "").ToLower())
                                           .ToArray();

                    foreach (var query in textQueries)
                    {
                        if (x.Text == null || !x.Text.ToLower().Contains(query))
                            return false;
                    }
                }

                if (!string.IsNullOrWhiteSpace(criteria.IgnoreText))
                {
                    var textQueries = Regex.Matches(criteria.IgnoreText, @"[\""].+?[\""]|[^ ]+")
                                           .Cast<Match>()
                                           .Select(m => m.Value.Replace("\"", "").ToLower())
                                           .ToArray();

                    foreach (var query in textQueries)
                    {
                        if (!string.IsNullOrWhiteSpace(x.Text) && x.Text.ToLower().Contains(query))
                            return false;
                    }
                }

                if (!string.IsNullOrWhiteSpace(criteria.CardType))
                {
                    var textQueries = Regex.Matches(criteria.CardType, @"[\""].+?[\""]|[^ ]+")
                                           .Cast<Match>()
                                           .Select(m => m.Value.Replace("\"", "").ToLower())
                                           .ToArray();

                    foreach (var query in textQueries)
                    {
                        if (x.Type == null || !x.Type.ToLower().Contains(query))
                            return false;
                    }
                }

                if (!string.IsNullOrWhiteSpace(criteria.CardSubType))
                {
                    var textQueries = Regex.Matches(criteria.CardSubType, @"[\""].+?[\""]|[^ ]+")
                                           .Cast<Match>()
                                           .Select(m => m.Value.Replace("\"", "").ToLower())
                                           .ToArray();

                    foreach (var query in textQueries)
                    {
                        if (x.SubTypes == null || !x.SubTypes.ToLower().Contains(query))
                            return false;
                    }
                }

                if (!string.IsNullOrWhiteSpace(criteria.Color))
                {
                    var textQueries = criteria.Color.Split(" ");

                    foreach (var query in textQueries)
                    {
                        if (x.ColorIdentity == null || !x.ColorIdentity.ToLower().Contains(GetColorCode(query)))
                            return false;
                    }
                }

                if (!string.IsNullOrWhiteSpace(criteria.IgnoreColor))
                {
                    var textQueries = criteria.IgnoreColor.Split(" ");

                    foreach (var query in textQueries)
                    {
                        if (!string.IsNullOrWhiteSpace(x.ColorIdentity) && x.ColorIdentity.ToLower().Contains(GetColorCode(query)))
                            return false;
                    }
                }

                return true;
            };
        }

        [HttpPost]
        public IActionResult GetAvailableLanguagesForSet(LanguageSetRequest request)
        {
            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                return BadRequest("Cards not in cache!");

            var setCode = request.Set?.Code;
            var cardName = request.Card?.Name;

            var languages = cachedMtgCards
                .Where(x => x.Set == setCode && x.Name == cardName)
                .Select(x => x.Lang)
                .Where(lang => !string.IsNullOrWhiteSpace(lang))
                .Distinct()
                .OrderBy(lang => lang)
                .ToList();

            return Ok(languages);
        }

        public class LanguageSetRequest
        {
            public MtgCardSetDto? Set { get; set; }
            public MtgCardDto? Card { get; set; }
        }

        [HttpPost]
        public IActionResult GetDistinctPrintingsForCard(CardRequest request)
        {
            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                return BadRequest("Cards not in cache!");

            var cardName = request.Card?.Name;
            var preferredLang = request.Card?.Lang ?? "en";

            var printingsBySet = cachedMtgCards
                .Where(x => x.Name == cardName)
                .GroupBy(x => x.Set)
                .Select(g => {
                    var preferred = g.FirstOrDefault(x => x.Lang == preferredLang);
                    return preferred ?? g.FirstOrDefault(x => x.Lang == "en") ?? g.First();
                })
                .ToList();

            return Ok(printingsBySet);
        }

        public class CardRequest
        {
            public MtgCardDto? Card { get; set; }
        }

        [HttpPost]
        public IActionResult GetAvailableLanguageOptionsForPrinting(PrintingRequest request)
        {
            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                return BadRequest("Cards not in cache!");

            var setCode = request.Printing?.Set;
            var cardName = request.Printing?.Name;

            var cards = cachedMtgCards
                .Where(x => x.Set == setCode && x.Name == cardName)
                .ToList();

            return Ok(cards);
        }

        public class PrintingRequest
        {
            public MtgCardDto? Printing { get; set; }
        }
    }


    public class MtgCardDropDownSearchCriteria
    {
        public HomebrewDto? Homebrew { get; set; }
        public List<MtgCardDto>? IgnoredCardList { get; set; }
        public string? ColorIdentity { get; set; }
        public string? Query { get; set; }
    }
    public class MtgCardSearchCriteria
    {
        public string? CmcTo { get; set; }
        public string? Name { get; set; }
        public string? Text { get; set; }
        public string? CardType { get; set; }
        public string? CardSubType { get; set; }
        public string? IgnoreText { get; set; }
        public string? Color { get; set; }
        public string? IgnoreColor { get; set; }
        public string? SetCode { get; set; }
        public string? SetType { get; set; }
        public string[]? ColorIdentity { get; set; }

        public DateTime? SetFromDate { get; set; }
        public DateTime? SetToDate { get; set; }
        public string? Legality { get; set; }
        public HomebrewDto? Homebrew { get; set; }
        public List<MtgCardDto>? IgnoredCardList { get; set; }
        public string? Language { get; set; }
    }

}
