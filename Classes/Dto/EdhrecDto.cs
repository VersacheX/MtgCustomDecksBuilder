using Persistence.Schema;

namespace BObj.Dto
{
    public class EdhrecDto
    {
        public static Dictionary<string, string> EDHREC_NODE = new Dictionary<string, string>
        {
            { "newcards", "New Cards" },
            { "highsynergycards", "High Synergy Cards" },
            { "topcards", "Top Cards" },
            { "gamechangers", "Game Changers" },
            { "creatures", "Creatures" },
            { "instants", "Instants" },
            { "sorceries", "Sorceries" },
            { "utilityartifacts", "Utility Artifacts" },
            { "enchantments", "Enchantments" },
            { "planeswalkers", "Planeswalkers" },
            { "utilitylands", "Utility Lands" },
            { "manaartifacts", "Mana Artifacts" },
            { "lands", "Lands" }
        };

        public static readonly Dictionary<string, string[]> EDHREC_SECTION_IDS = new(StringComparer.OrdinalIgnoreCase)
        {
            { "newcards", new[] { "newcards", "new-cards" } },
            { "highsynergycards", new[] { "highsynergycards", "high-synergy-cards", "high-lift-cards" } },
            { "topcards", new[] { "topcards", "top-cards" } },
            { "gamechangers", new[] { "gamechangers", "game-changers" } },
            { "creatures", new[] { "creatures" } },
            { "instants", new[] { "instants" } },
            { "sorceries", new[] { "sorceries" } },
            { "utilityartifacts", new[] { "utilityartifacts", "utility-artifacts" } },
            { "enchantments", new[] { "enchantments" } },
            { "planeswalkers", new[] { "planeswalkers" } },
            { "utilitylands", new[] { "utilitylands", "utility-lands" } },
            { "manaartifacts", new[] { "manaartifacts", "mana-artifacts" } },
            { "lands", new[] { "lands" } }
        };

        public static string GetDisplayName(string key)
            => EDHREC_NODE.TryGetValue(key, out var value) ? value : key;

        public static IEnumerable<string> GetSectionIds(string key)
        {
            if (EDHREC_SECTION_IDS.TryGetValue(key, out var sectionIds))
                return sectionIds;

            return new[] { key };
        }

        public string[] EdhrecNodes = EDHREC_NODE.Values.ToArray();
        public Dictionary<string, List<string>>? EdhrecCardGroupLists { get; set; }
        public Dictionary<string, List<string>>? EdhrecPercentInUserDeckLists { get; set; }
        public Dictionary<string, List<string>>? EdhrecSynergy { get; set; }        
        public Dictionary<string, List<MtgCardDto>>? MtgCardGroupLists { get; set; }
    }
}
