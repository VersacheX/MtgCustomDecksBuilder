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
                var formatKey = string.Concat((GameFormatName ?? string.Empty).Where(char.IsLetterOrDigit));
                var isLegalInFormat = card.MtgCardLegalities?.Any(legality =>
                    string.Equals(string.Concat((legality.Format ?? string.Empty).Where(char.IsLetterOrDigit)), formatKey, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(legality.Legality, "legal", StringComparison.OrdinalIgnoreCase)) ?? false;
                if (!isLegalInFormat)
                {
                    return false;
                }

                var existingSets = card.MtgCardSets ?? new List<MtgCardSetDto>();

                var hasValidSetType = true;
                var isInAllowedSet = true;
                if (AllowedSets?.Count() > 0)
                {
                    hasValidSetType = AllowedSets.Any(allowedSet => existingSets.Any(cardSet => cardSet.SetType == allowedSet.Type));
                    isInAllowedSet = AllowedSets.Any(allowedSet => existingSets.Any(cardSet => cardSet.ScryfallId.ToString() == allowedSet.ScryfallId));
                }

                return hasValidSetType && isInAllowedSet;
            }
            catch
            {
                return false;
            }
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
