using System;
using System.Collections.Generic;

namespace Persistence.Schema
{
    public partial class ScryfallMtgSet
    {
        public ScryfallMtgSet()
        {
            DeckRuleCriteriaAllowedSets = new HashSet<DeckRuleCriteriaAllowedSet>();
        }

        public Guid Id { get; set; }
        public string Code { get; set; } = null!;
        public string? MtgoCode { get; set; }
        public string? ArenaCode { get; set; }
        public string Name { get; set; } = null!;
        public string Uri { get; set; } = null!;
        public string ScryfallUri { get; set; } = null!;
        public string SearchUri { get; set; } = null!;
        public DateTime? ReleasedAt { get; set; }
        public string SetType { get; set; } = null!;
        public int CardCount { get; set; }
        public bool Digital { get; set; }
        public bool NonFoilOnly { get; set; }
        public bool FoilOnly { get; set; }
        public string IconSvgUri { get; set; } = null!;
        public string? ParentSetCode { get; set; }
        public int? TcgPlayerId { get; set; }
        public string? BlockCode { get; set; }
        public string? Block { get; set; }
        public DateTime LastCrawledAt { get; set; }

        public virtual ICollection<DeckRuleCriteriaAllowedSet> DeckRuleCriteriaAllowedSets { get; set; }
    }
}
