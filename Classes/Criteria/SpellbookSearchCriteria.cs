using BObj.Dto;

namespace BObj.Criteria
{
    public class SpellbookSearchCriteria
    {
        public HomebrewDto? Homebrew { get; set; }
        public List<MtgCardDto>? MtgCards { get; set; }
    }
}
