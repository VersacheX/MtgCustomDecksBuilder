using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;

namespace BObj.Dto
{
    public class HomebrewDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? GameFormatName { get; set; }
        public List<AllowedSetDto>? AllowedSets { get; set; }
        public List<SetTypeDto>? SetTypes { get; set; }

        // Additional properties and methods can be added as needed
        public static HomebrewDto FromEntity (DeckRuleCriterion entity)
        {
            return new HomebrewDto
            {
                Id = entity.DeckRuleCriterionPk,
                Name = entity.Name,
                GameFormatName = entity.GameFormatFkNavigation?.Name,
                AllowedSets = entity.DeckRuleCriteriaAllowedSets.Select(allowedSet => new AllowedSetDto
                {
                    Id = allowedSet.MtgSetFk ?? 0,
                    ScryfallId = allowedSet.ScryfallMtgSetId?.ToString(),
                    Type = allowedSet.ScryfallMtgSet?.SetType
                }).ToList(),
                SetTypes = entity.DeckRuleCriteriaSetTypes.Select(setType => new SetTypeDto
                {
                    Id = setType.SetTypeFk ?? 0,
                    Name = setType.SetTypeFkNavigation.Name
                }).ToList()
            };
        }

        public bool IsCardLegal(MtgCardDto card, IMemoryCache cache)
        {
            try
            {
                var isLegalInFormat = card.MtgCardLegalities?.Any(legality => legality.Format == GameFormatName && legality.Legality.ToLower() == "legal") ?? false;

                if (cache.TryGetValue("ScryfallSetsCache", out List<ScryfallMtgSet> sets)) {

                    var existSets = card.MtgCardSets;

                    var hasValidSetType = true;
                    var isInAllowedSet = true;
                    if (AllowedSets?.Count() > 0 /*&& SetTypes != null*/)
                    {
                        hasValidSetType = AllowedSets.Any(allowedSet => existSets.Any(cardSet => cardSet.SetType == allowedSet.Type));

                        isInAllowedSet = AllowedSets.Any(allowedSet => existSets.Any(cardSet => cardSet.ScryfallId.ToString() == allowedSet.ScryfallId));
                    }

                    return isLegalInFormat && hasValidSetType && isInAllowedSet;
                }

            }
            catch (Exception ex)
            {

            }

            return true;
        }
    }

    public class AllowedSetDto
    {
        public int Id { get; set; }
        public string? ScryfallId { get; set; }
        public string? Type { get; set; }
    }

    public class SetTypeDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }
}
