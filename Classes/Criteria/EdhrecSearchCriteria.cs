using BObj.Dto;

namespace BObj.Criteria
{
    public class EdhrecSearchCriteria
    {
        public string? CommanderName { get; set; }
        public string? CommanderName2 { get; set; }
        public HomebrewDto? Homebrew { get; set; }
        public List<MtgCardDto>? MtgCards { get; set; }
    }
}
