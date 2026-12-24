using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;
using BObj.Dto;
using Microsoft.EntityFrameworkCore;

public class MtgCardCacheService
{
    private readonly IMemoryCache _cache;
    private readonly MtgCustomDecksBuilderContext _dbContext;

    public MtgCardCacheService(IMemoryCache cache, MtgCustomDecksBuilderContext dbContext)
    {
        _cache = cache;
        _dbContext = dbContext;
    }

    public void LoadCaches()
    {
        var scryfallSets = _dbContext.ScryfallMtgSets.ToList();
        var scryfallSetsById = scryfallSets
            .GroupBy(x => x.Id.ToString())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        _cache.Set("ScryfallSetsCache", scryfallSets);

        List<string> excludedLayouts = new List<string>
        {
            "token","art_series","host","augment","scheme","emblem","planar","vanguard","double_faced_token"
        };

        var allCards = new List<ScryfallCard>();
        int chunkSize = 10000;
        int totalCount = _dbContext.ScryfallCards
            .Count(x => x.Object != null && x.Object.ToLower() == "card"
                     && !excludedLayouts.Contains(x.Layout != null ? x.Layout.ToLower() : "")
                     && x.Games != null && x.Games.ToLower().Contains("paper")
                     && x.OracleId != null);

        for (int i = 0; i < totalCount; i += chunkSize)
        {
            var chunk = _dbContext.ScryfallCards
                .AsNoTracking()
                .Where(x => x.Object != null && x.Object.ToLower() == "card"
                         && !excludedLayouts.Contains(x.Layout != null ? x.Layout.ToLower() : "")
                         && x.Games != null && x.Games.ToLower().Contains("paper")
                         && x.OracleId != null)
                .Include(c => c.ScryfallCardImageUris)
                .Include(c => c.ScryfallCardLegalities)
                .Include(c => c.ScryfallCardPurchaseUris)
                .Include(c => c.ScryfallCardRelatedUris)
                .Include(c => c.ScryfallCardFaces)
                .OrderBy(x => x.Id)
                .Skip(i)
                .Take(chunkSize)
                .ToList();

            allCards.AddRange(chunk);
        }

        //_cache.Set("ScryfallCardsCache", allCards);

        List<string> languages = allCards.DistinctBy(x => x.Lang).Select(x => x.Lang).ToList();
        _cache.Set("Languages", languages);

        var variantList = new Dictionary<string, List<ScryfallMtgSet>>();
        foreach (var card in allCards)
        {
            scryfallSetsById.TryGetValue(card.SetId ?? string.Empty, out var set);
            if (set != null && card.OracleId != null)
            {
                if (!variantList.TryGetValue(card.OracleId, out var variants))
                {
                    variants = new List<ScryfallMtgSet>();
                    variantList.Add(card.OracleId, variants);
                }
                if (!variants.Any(existingSet => existingSet.Id == set.Id))
                    variants.Add(set);
            }
        }
        //_cache.Set("ScryfallCardVariantCache", variantList);

        var mtgCardDtos = allCards
            .Select(card => MtgCardDto.FromScryfallEntity(card, variantList, scryfallSetsById))
            .ToList();

        _cache.Set("MtgCardDtosCache", mtgCardDtos);
    }
}