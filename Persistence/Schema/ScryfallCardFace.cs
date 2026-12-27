using System;
using System.Collections.Generic;

namespace Persistence.Schema
{
    public partial class ScryfallCardFace
    {
        public int ScryfallCardFacePk { get; set; }
        public int ScryfallCardFk { get; set; }
        public string? Object { get; set; }
        public string? Name { get; set; }
        public string? ManaCost { get; set; }
        public string? TypeLine { get; set; }
        public string? OracleText { get; set; }
        public string? Colors { get; set; }
        public string? ColorIndicator { get; set; }
        public string? Power { get; set; }
        public string? Toughness { get; set; }
        public string? Artist { get; set; }
        public string? ArtistId { get; set; }
        public string? IllustrationId { get; set; }
        public string? Small { get; set; }
        public string? Normal { get; set; }
        public string? Large { get; set; }
        public string? Png { get; set; }
        public string? ArtCrop { get; set; }
        public string? BorderCrop { get; set; }

        public virtual ScryfallCard ScryfallCardFkNavigation { get; set; } = null!;
    }
}
