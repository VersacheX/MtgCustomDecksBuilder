using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;
using System.Linq.Expressions;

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
                GameFormatName = entity.GameFormatFkNavigation.Name,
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

        //public bool IsCardLegal(MtgCard card, IMemoryCache cache)
        //{
        //    if (AllowedSets != null && SetTypes != null)
        //    {
        //        var isLegalInFormat = card.MtgCardLegalities.Any(legality => legality.Format == GameFormatName && legality.Legality.ToLower() == "legal");

        //        var hasValidSetType = AllowedSets.Any(allowedSet => card.MtgCardSets.Any(cardSet => cardSet.MtgSetFkNavigation.Type == allowedSet.Type));

        //        var isInAllowedSet = AllowedSets.Any(allowedSet => card.MtgCardSets.Any(cardSet => cardSet.MtgSetFk == allowedSet.Id));

        //        return isLegalInFormat && hasValidSetType && isInAllowedSet;
        //    }

        //    return true;
        //}

        public bool IsCardLegal(MtgCardDto card, IMemoryCache cache)
        {
            try
            {
                var isLegalInFormat = card.MtgCardLegalities?.Any(legality => legality.Format == GameFormatName && legality.Legality.ToLower() == "legal") ?? false;

                if (//cache.TryGetValue("ScryfallCardsCache", out List<ScryfallCard> cards) &&
                    cache.TryGetValue("ScryfallSetsCache", out List<ScryfallMtgSet> sets))
                {
                    //var scryfallCard = cards.Where(X => X.ScryfallCardPk == card.ScryfallCardFk);
                    //var variantCards = cards.Where(x => x.OracleId == card.OracleID).ToList();
                    //List<ScryfallMtgSet> existSets = variantCards.Select(c => sets.FirstOrDefault(s => s.Id.ToString() == c.SetId)).ToList();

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

        //public Expression<Func<MtgCard, bool>> BuildCardLegalPredicate()
        //{
        //    return card =>
        //        (AllowedSets != null && AllowedSets.Any() && SetTypes != null && SetTypes.Any()) &&
        //        card.MtgCardLegalities.Any(legality => legality.Format == GameFormatName && legality.Legality == "Legal") &&
        //        card.MtgCardSets.Any(cardSet => AllowedSets.Any(allowedSet =>
        //            cardSet.MtgSetFkNavigation.Type == allowedSet.Type ||
        //            cardSet.MtgSetFk == allowedSet.Id));
        //}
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
