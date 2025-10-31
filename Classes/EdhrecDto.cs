using BObj.Dto;
using Persistence.Schema;

namespace Bobj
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

        public string[] EdhrecNodes = EDHREC_NODE.Values.ToArray();
        public Dictionary<string, List<string>>? EdhrecCardGroupLists { get; set; }
        public Dictionary<string, List<string>>? EdhrecPercentInUserDeckLists { get; set; }
        public Dictionary<string, List<string>>? EdhrecSynergy { get; set; }        
        public Dictionary<string, List<MtgCardDto>>? MtgCardGroupLists { get; set; }
    }
}
