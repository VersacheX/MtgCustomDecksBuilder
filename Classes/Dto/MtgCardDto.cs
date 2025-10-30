using BObj.Scryfall;
using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;

namespace BObj.Dto
{
    public class MtgCardDto
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? ImageUrl { get; set; }
        public string? Flavor { get; set; }
        public string? Artist { get; set; }
        public string? SetSymbolUri { get; set; }
        public string? Border { get; set; }
        public decimal? Cmc { get; set; }
        public string? ColorIdentity { get; set; }
        public string? Colors { get; set; }
        public string? Hand { get; set; }
        public bool? IsMultiColor { get; set; }
        public bool? IsColorless { get; set; }
        public string? Layout { get; set; }
        public string? Life { get; set; }
        public string? Loyalty { get; set; }
        public string? ManaCost { get; set; }
        public string? MultiverseId { get; set; }
        public string? Names { get; set; }
        public string? Number { get; set; }
        public string? OriginalText { get; set; }
        public string? OriginalType { get; set; }
        public string? Power { get; set; }
        public string? Printings { get; set; }
        public string? Rarity { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public bool? Reserved { get; set; }
        public string? Set { get; set; }
        public string? SetName { get; set; }
        public string? Source { get; set; }
        public bool? Starter { get; set; }
        public string? SubTypes { get; set; }
        public string? SuperTypes { get; set; }
        public string? Text { get; set; }
        public bool? Timeshifted { get; set; }
        public string? Toughness { get; set; }
        public string? Type { get; set; }
        public string? Types { get; set; }
        public string? Watermark { get; set; }
        public ICollection<MtgCardLegalityDto>? MtgCardLegalities { get; set; }
        public ICollection<MtgCardSetDto>? MtgCardSets { get; set; }
        public ICollection<ScryfallCardFaceDto>? ScryfallCardFaces { get; set; }

        public string? EdhrecIncludeStats { get; set; }
        public double SynergyPercent { get; set; } = 0.0;
        public decimal? TcgPlayerMarketValue { get; set; }

        public string? MtgCardId { get; set; }
        public int? ScryfallCardFk { get; set; }
        public string? OracleID { get; set; }
        public string? Lang { get; set; }
        public string[]? Keywords { get; set; }

        public static MtgCardDto FromEntity(MtgCard card, IMemoryCache cache)
        {
            return new MtgCardDto
            {
                Id = card.MtgCardPk,
                Name = card.Name,
                ImageUrl = card.ImageUrl,
                Flavor = card.Flavor,
                Artist = card.Artist,
                Border = card.Border,
                Cmc = card.Cmc,
                ColorIdentity = card.ColorIdentity,
                Colors = card.Colors,
                Hand = card.Hand,
                IsMultiColor = card.IsMultiColor,
                IsColorless = card.IsColorless,
                Layout = card.Layout,
                Life = card.Life,
                Loyalty = card.Loyalty,
                ManaCost = card.ManaCost,
                MultiverseId = card.MultiverseId,
                Names = card.Names,
                Number = card.Number,
                OriginalText = card.OriginalText,
                OriginalType = card.OriginalType,
                Power = card.Power,
                Printings = card.Printings,
                Rarity = card.Rarity,
                ReleaseDate = card.ReleaseDate,
                Reserved = card.Reserved,
                Set = card.Set,
                SetName = card.SetName,
                Source = card.Source,
                Starter = card.Starter,
                SubTypes = card.SubTypes,
                SuperTypes = card.SuperTypes,
                Text = card.Text,
                Timeshifted = card.Timeshifted,
                Toughness = card.Toughness,
                Type = card.Type,
                Types = card.Types,
                Watermark = card.Watermark,
                MtgCardId = card.Id,
                TcgPlayerMarketValue = SetTcgPlayerMarketValue(card, cache),
                MtgCardLegalities = card.MtgCardLegalities.Select(legality => new MtgCardLegalityDto
                {
                    Id = legality.MtgCardLegalityPk,
                    Format = legality.Format,
                    Legality = legality.Legality
                }).ToList(),
                MtgCardSets = card.MtgCardSets.Select(set => new MtgCardSetDto
                {
                    Id = set.MtgCardSetPk,
                    SetName = set.MtgSetFkNavigation.Name,
                    SetType = set.MtgSetFkNavigation.Type,
                    MtgSetFk = set.MtgSetFk
                }).ToList()
            };
        }
        
        private static decimal? SetTcgPlayerMarketValue(MtgCard card, IMemoryCache cache)
        {
            decimal? resVal = null;
            if (cache.TryGetValue("CardData", out List<ScryfallCardDto> cachedScryfallCards))
            {
                ScryfallCardDto[] possibleCards = cachedScryfallCards.Where(x => x.Name.ToLower() == card.Name.ToLower() && x.Set.ToLower() == card.Set.ToLower()).ToArray();

                if (possibleCards.Length == 1)
                {
                    if (possibleCards[0]?.Prices?.Usd != null)
                        resVal = decimal.Parse(possibleCards[0].Prices.Usd);
                }
                else if (possibleCards.Length > 1)
                {
                    ScryfallCardDto scryfallCard = possibleCards.Where(x => x.Artist == card.Artist).FirstOrDefault();
                    if (scryfallCard?.Prices?.Usd != null)
                    {
                        resVal = decimal.Parse(scryfallCard.Prices.Usd);
                    }

                }
            }

            return resVal;
        }

        public static MtgCardDto FromScryfallEntity(ScryfallCard card, /*List<MtgCardDto> cards,*/ Dictionary<string, List<ScryfallMtgSet>> cardVariants,
            List<ScryfallMtgSet> sets/*, IMemoryCache cache*/)
        {
            //cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cards);
            //cache.TryGetValue("ScryfallCardVariantCache", out Dictionary<string, List<ScryfallMtgSet>> cardVariants);
            ////cache.TryGetValue("ScryfallCardsCache", out List<ScryfallCard> cards);
            //cache.TryGetValue("ScryfallSetsCache", out List<ScryfallMtgSet> sets);

            //var variantCards = cards.Where(x=>x.OracleId == card.OracleId).ToList();
            List<ScryfallMtgSet> existSets = cardVariants[card.OracleId];
                //variantCards.Select(c=> sets.FirstOrDefault(s=>s.Id.ToString() == c.SetId)).ToList();

            return new MtgCardDto
            {
                ScryfallCardFk = card.ScryfallCardPk,
                Name = card.Name,
                Lang = card.Lang,
                ImageUrl = card.ScryfallCardImageUris?.FirstOrDefault()?.Normal,
                Flavor = card.Frame,
                Artist = card.Artist,
                SetSymbolUri = sets.FirstOrDefault(x=> x.Id.ToString() == card.SetId)?.IconSvgUri,
                Border = card.BorderColor,
                Cmc = card.Cmc != null ? Convert.ToDecimal(card.Cmc) : null, 
                ColorIdentity = card.ColorIdentity,
                Colors = card.Colors,
                Hand = null,
                IsMultiColor = card.Colors?.IndexOf(",") > 0,
                IsColorless = string.IsNullOrWhiteSpace( card.Colors),
                Keywords = card.Keywords?.Split(','),
                Layout = card.Layout,
                Life = null,
                Loyalty = null,
                ManaCost = card.ManaCost,
                MultiverseId = card.MultiverseIds,
                Names = card.Name,
                Number = card.CollectorNumber,
                OriginalText = null,
                OriginalType = null,
                Power = null,
                Printings = null,
                Rarity = card.Rarity,
                ReleaseDate = card.ReleasedAt,
                Reserved = card.Reserved,
                Set = card.Set,
                SetName = card.SetName,
                Source = null,
                Starter = null,
                SubTypes = card.TypeLine?.IndexOf("—") > 0 ? string.Join(",", card.TypeLine.Substring(card.TypeLine.IndexOf("—")+1).Trim().Split(' ')) : null,
                SuperTypes = GetScryfallCardSuperTypes(card),
                Text = card.OracleText,
                Timeshifted = null,
                Toughness = null,
                Type = card.TypeLine,
                Types = GetScryfallCardTypes(card),
                Watermark = null,
                MtgCardId = card.Id,
                OracleID = card.OracleId,
                // Legalities
                MtgCardLegalities = card.ScryfallCardLegalities?
                                            .SelectMany(MapScryfallLegalities)
                                            .ToList(),
                // Sets
                MtgCardSets = existSets.Select(MtgCardSetDto.FromScryfallEntity).ToList(),
                ScryfallCardFaces = card.ScryfallCardFaces.Select(face => new ScryfallCardFaceDto
                {
                    ScryfallCardFacePK = face.ScryfallCardFacePk,
                    ScryfallCardFK = face.ScryfallCardFk,
                    Object = face.Object,
                    Name = face.Name,
                    Mana_Cost = face.ManaCost,
                    Type_Line = face.TypeLine,
                    Oracle_Text = face.OracleText,
                    Colors = face.Colors?.Split(',').ToArray(),
                    Color_Indicator = face.ColorIndicator?.Split(',').ToArray(),
                    Power = face.Power,
                    Toughness = face.Toughness,
                    Artist = face.Artist,
                    Artist_Id = face.ArtistId,
                    Illustration_Id = face.IllustrationId,
                    Image_Uris = new ScryfallCardImageUris
                    {
                        Small = face.Small,
                        Normal = face.Normal,
                        Large = face.Large,
                        Png = face.Png,
                        Art_Crop = face.ArtCrop,
                        Border_Crop = face.BorderCrop
                    }
                }).ToList()
            };
        }

        private static string GetScryfallCardTypes(ScryfallCard card)
        {
            if (string.IsNullOrWhiteSpace(card.TypeLine))
                return string.Empty;

            // Get the first part before the dash (supertypes + types)
            string firstPart = card.TypeLine.Contains("—")
                ? card.TypeLine.Substring(0, card.TypeLine.IndexOf("—")).Trim()
                : card.TypeLine.Trim();

            // Split into words and remove any that are in MtgCardSuperTypes
            var typeWords = firstPart.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(word => !MtgCardSuperTypes.Contains(word, StringComparer.OrdinalIgnoreCase))
                .ToList();

            // Join remaining words as the type
            return string.Join(",", typeWords);
        }

        private static string GetScryfallCardSuperTypes(ScryfallCard card)
        {
            if (string.IsNullOrWhiteSpace(card.TypeLine))
                return string.Empty;

            // Get the first part before the dash (supertypes + types)
            string firstPart = card.TypeLine.Contains("—")
                ? card.TypeLine.Substring(0, card.TypeLine.IndexOf("—")).Trim()
                : card.TypeLine.Trim();

            // Split into words and keep only those that are in MtgCardSuperTypes
            var superTypes = firstPart.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(word => MtgCardSuperTypes.Contains(word, StringComparer.OrdinalIgnoreCase))
                .ToList();

            return string.Join(",", superTypes);
        }

        private static List<string> MtgCardSuperTypes = new List<string>
        {
            "Basic", "Legendary", "Ongoing", "World", "Snow", "Host", "Conspiracy"
        };

        public static List<MtgCardLegalityDto> MapScryfallLegalities(ScryfallCardLegality legality)
        {
            var legalities = new List<MtgCardLegalityDto>();
            var properties = typeof(ScryfallCardLegality)
                .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                .Where(p => p.PropertyType == typeof(string) && p.Name != nameof(ScryfallCardLegality.ScryfallCardLegalitiesPk) && p.Name != nameof(ScryfallCardLegality.ScryfallCardFk));

            foreach (var prop in properties)
            {
                var value = prop.GetValue(legality) as string;
                if (!string.IsNullOrWhiteSpace(value))
                {
                    legalities.Add(new MtgCardLegalityDto
                    {
                        Id = legality.ScryfallCardLegalitiesPk,
                        Format = prop.Name,
                        Legality = value
                    });
                }
            }
            return legalities;
        }
    }

    public class MtgCardLegalityDto
    {
        public int Id { get; set; }
        public string? Format { get; set; }
        public string? Legality { get; set; }
    }

    public class MtgCardSetDto
    {
        public int Id { get; set; }
        public string? SetName { get; set; }
        public string? SetType { get; set; }
        public int? MtgSetFk { get; set; }
        public string? ScryfallId { get; set; }
        public string? Code { get; set; }
        public DateTime? ReleasedAt { get; set; }

        public static MtgCardSetDto FromScryfallEntity(ScryfallMtgSet set)
        {
            return new MtgCardSetDto
            {
                ScryfallId = set.Id.ToString(),
                SetName = set.Name,
                SetType = set.SetType,
                Code = set.Code,
                ReleasedAt = set.ReleasedAt
            };
        }
    }
}
