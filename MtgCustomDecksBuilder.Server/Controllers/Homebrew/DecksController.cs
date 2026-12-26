using BObj;
using BObj.Dto;
using BObj.Scryfall;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MtgCustomDecksBuilder.Server.Tools;
using Persistence.Schema;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace MtgCustomDecksBuilder.Server.Controllers
{
    [ApiController]
    [Route("[controller]/[action]")]
    [Authorize]
    public class DecksController : BaseController
    {
        private readonly MtgCustomDecksBuilderContext _masterContext;
        private readonly IMemoryCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;
        //private readonly ImageProcessor _imageProcessor;

        public DecksController(MtgCustomDecksBuilderContext masterContext, IMemoryCache cache, IHttpClientFactory httpClientFactory/*, ImageProcessor imageProcessor*/)
        {
            _masterContext = masterContext;
            _cache = cache;
            _httpClientFactory = httpClientFactory;
            //_imageProcessor = imageProcessor;
        }

        [HttpPost]
        public async Task<IActionResult> GetUserDecks(GetUserDecksCriteria criteria)
        {
            int userId = GetUserId();

            // Load decks for the logged-in user, including DeckRuleCriteria navigation property
            var decks = await _masterContext.UserDecks
                .Where(d => d.UserFk == userId)
                .Include(d => d.DeckRuleCriteriaFkNavigation)
                .ToListAsync();

            // Map to UserDeckDto and populate Homebrew
            var deckDtos = decks.Select(deck =>
            {
                var dto = UserDeckDto.FromEntity(deck);
                if (deck.DeckRuleCriteriaFkNavigation != null)
                {
                    dto.Homebrew = HomebrewDto.FromEntity(deck.DeckRuleCriteriaFkNavigation);
                }
                return dto;
            }).ToList();

            return Ok(deckDtos);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetDeckImagesZip(int id)
        {
            // Retrieve the deck from the database
            UserDeck? deck = await _masterContext.UserDecks
                                        .Include(deck => deck.UserDeckCards)
                                        .FirstOrDefaultAsync(x => x.UserDeckPk == id);

            if (deck == null)
            {
                return BadRequest("Somebody jacked your deck");
            }

            UserDeckDto userDeck = UserDeckDto.FromEntity(deck);

            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
            {
                throw new Exception("Cards not in cache!");
            }
            var (resolvedDeckEntries, hasBackfillUpdates) = await ResolveDeckEntriesAsync(deck.UserDeckCards.ToList(), cachedMtgCards);
            List<MtgCardDto> deckList = resolvedDeckEntries.Select(x => x.Card).ToList();

            if (hasBackfillUpdates)
            {
                await _masterContext.SaveChangesAsync();
            }


            var mtgCards = deckList.Select(dto => new MtgCard
            {
                //Id = dto.Id,
                Name = dto.Name,
                ImageUrl = dto.ImageUrl,
                MultiverseId = dto.MultiverseId
            }).ToList();

            // Create a zip file
            string zipPath = Path.Combine(Path.GetTempPath(), $"deck_{id}.zip");
            if (System.IO.File.Exists(zipPath))
                System.IO.File.Delete(zipPath);
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            using (var httpClient = _httpClientFactory.CreateClient())
            {
                var existingEntryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var card in mtgCards)
                {
                    if (!string.IsNullOrEmpty(card.ImageUrl))
                    {
                        string printingIdentifier = !string.IsNullOrWhiteSpace(card.MultiverseId)
                            ? card.MultiverseId
                            : card.Id?.ToString() ?? Regex.Replace(card.Name ?? "card", "[^a-zA-Z0-9_-]", "_");

                        string baseFileName = $"card_{printingIdentifier}.png";
                        string entryName = baseFileName;
                        int index = 1;
                        while (!existingEntryNames.Add(entryName))
                        {
                            entryName = $"card_{printingIdentifier}_{index}.png";
                            index++;
                        }

                        try
                        {
                            byte[] imageBytes = await httpClient.GetByteArrayAsync(card.ImageUrl);
                            var entry = zip.CreateEntry(entryName, CompressionLevel.Fastest);
                            using var entryStream = entry.Open();
                            await entryStream.WriteAsync(imageBytes, 0, imageBytes.Length);
                        }
                        catch
                        {
                            // skip images that fail to download and continue with the rest
                        }
                    }
                }
            }

            // Return the zip file
            var zipBytes = await System.IO.File.ReadAllBytesAsync(zipPath);
            return File(zipBytes, "application/zip", $"deck_{id}.zip");
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            UserDeck? deck = await _masterContext.UserDecks
                                    .Include(deck=>deck.UserDeckCards)
                                    .FirstOrDefaultAsync(x => x.UserDeckPk == id);

            if (deck == null)
            {
                return BadRequest("Somebody jacked your deck");
            }

            UserDeckDto userDeck = UserDeckDto.FromEntity(deck);

            if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedDtoCards))
            {
                return BadRequest("Cache not found");
            }

            var (resolvedDeckEntries, hasLegacyBackfillUpdates) = await ResolveDeckEntriesAsync(deck.UserDeckCards.ToList(), cachedDtoCards);

            if (hasLegacyBackfillUpdates)
            {
                await _masterContext.SaveChangesAsync();
            }

            List<MtgCardDto> deckList = resolvedDeckEntries.Select(x => x.Card).ToList();
                
            List<int?> commanderIds = new List<int?>();
            commanderIds = resolvedDeckEntries.Where(x => x.DeckEntry.IsCommander == true).Select(x=>x.Card.ScryfallCardFk).ToList();

            int? companionId = resolvedDeckEntries.FirstOrDefault(x => x.DeckEntry.IsCompanion == true).Card?.ScryfallCardFk;

            MtgCardDto?[] commanders = new MtgCardDto?[2] { null, null };
            MtgCardDto? companion = null;

            if(companionId > 0)
            {
                companion = deckList.FirstOrDefault(x => x.ScryfallCardFk == companionId);
            }

            for(int i = 0; i < commanderIds.Count; i++)
            {
                commanders[i] = deckList.FirstOrDefault(x => x.ScryfallCardFk == commanderIds[i]);
            }

            if(deck.DeckRuleCriteriaFk != null)
            {
                DeckRuleCriterion? criteron = _masterContext.DeckRuleCriteria
                    .Include(x => x.GameFormatFkNavigation)
                    .Include(x => x.MtgFormatFkNavigation)
                    .Include(x => x.DeckRuleCriteriaAllowedSets)
                        .ThenInclude(x=>x.ScryfallMtgSet)
                    .Include(x => x.DeckRuleCriteriaSetTypes)
                        .ThenInclude(x => x.SetTypeFkNavigation)
                    .FirstOrDefault(x => x.DeckRuleCriterionPk == deck.DeckRuleCriteriaFk);

                if(criteron != null)
                {
                    userDeck.Homebrew = HomebrewDto.FromEntity(criteron);
                }
                
            }

            userDeck.Commander1 = commanders[0];
            userDeck.Commander2 = commanders[1];
            userDeck.Companion = companion;
            userDeck.DeckList = deckList.ToArray();            

            return Ok(userDeck);
        }

        [HttpPost]
        public async Task<IActionResult> Import(DeckImportData data)
        {
            List<MtgCardDto> deckList = new List<MtgCardDto>();
            List<string> unresolvedRows = new List<string>();
            if (!string.IsNullOrWhiteSpace(data.DeckList))
            {
                string[] rows = data.DeckList.Split('\n');
                bool ignoreRemainingRows = false;
                int rowNumber = 0;

                foreach (string row in rows)
                {
                    rowNumber++;
                    if (ignoreRemainingRows || string.IsNullOrWhiteSpace(row))
                        continue;

                    string trimmedRow = row.Trim();
                    if (trimmedRow.StartsWith("SIDEBOARD:", StringComparison.OrdinalIgnoreCase))
                    {
                        ignoreRemainingRows = true;
                        continue;
                    }

                    try
                    {
                        var match = Regex.Match(trimmedRow, @"^(\d+)\s+(.+?)\s*\(([^\)]+)\)\s+([^\s]+)");
                        if (!match.Success)
                        {
                            unresolvedRows.Add($"Row {rowNumber}: Could not parse '{trimmedRow}'.");
                            continue;
                        }

                        int cardCount = int.Parse(match.Groups[1].Value);
                        string cardName = match.Groups[2].Value.Trim();
                        string alternateCardName = cardName.Replace(" / ", " // ").Trim();
                        string cardSet = match.Groups[3].Value.Trim();
                        string cardNumber = Regex.Replace(match.Groups[4].Value.Trim(), @"[^a-zA-Z0-9\-]", "");

                        if (!_cache.TryGetValue("MtgCardDtosCache", out List<MtgCardDto> cachedMtgCards))
                            throw new Exception("Cards not in cache!");

                        string lang = "en";
                        var card = cachedMtgCards
                            .FirstOrDefault(x => x.Lang.ToLower() == lang && x.Name == cardName && x.Set == cardSet && x.Number == cardNumber)
                            ?? cachedMtgCards
                            .FirstOrDefault(x => x.Lang.ToLower() == lang && x.Name == alternateCardName && x.Set == cardSet && x.Number == cardNumber)
                            ?? cachedMtgCards
                            .FirstOrDefault(x => x.Lang.ToLower() == lang && x.Name == cardName);

                        card ??= cachedMtgCards
                            .FirstOrDefault(x => x.Lang.ToLower() == lang && x.Name == alternateCardName);

                        if (card == null)
                        {
                            unresolvedRows.Add($"Row {rowNumber}: Could not resolve '{cardName}' ({cardSet}) {cardNumber}.");
                            continue;
                        }

                        for (int i = 0; i < cardCount; i++)
                            deckList.Add(card);
                    }
                    catch (Exception ex)
                    {
                        unresolvedRows.Add($"Row {rowNumber}: {ex.Message}");
                        continue;
                    }
                }
            }

            if (unresolvedRows.Count > 0 && data.AllowPartialImport != true)
            {
                return BadRequest(new
                {
                    Message = "Some rows could not be resolved. No deck changes were saved.",
                    UnresolvedRows = unresolvedRows
                });
            }

            if (deckList.Count == 0)
                return BadRequest("No cards could be resolved from the provided deck list.");

            // Save the resolved cards immediately into a deck
            var saveCriteria = new SaveDeckCriteria
            {
                Id = data.DeckId,
                Name = data.DeckName,
                Commander1 = data.Commander1,
                Commander2 = data.Commander2,
                Companion = data.Companion,
                Homebrew = data.Homebrew,
                DeckList = deckList.ToArray()
            };

            saveCriteria.DeckList = RemoveCommanderAndCompanion(
                saveCriteria.DeckList, saveCriteria.Commander1, saveCriteria.Commander2, saveCriteria.Companion);

            int? savedDeckId = saveCriteria.Id;
            if (saveCriteria.Id > 0)
            {
                var updateResult = await UpdateDeck(saveCriteria);
                if (updateResult is not OkResult && updateResult is not OkObjectResult)
                {
                    return updateResult;
                }
            }
            else
                savedDeckId = await CreateNewDeck(saveCriteria);

            return Ok(savedDeckId);
        }

        [HttpPost]
        public async Task<IActionResult> Save(SaveDeckCriteria criteria)
        {
            try
            {
                criteria.DeckList ??= Array.Empty<MtgCardDto>();

                if (criteria.DeckList.Length < 1 && !CanSaveDeckWithoutCards(criteria))
                    return BadRequest("A deck has to have cards in it");

                criteria.DeckList = RemoveCommanderAndCompanion(criteria.DeckList, criteria.Commander1, criteria.Commander2, criteria.Companion);

                int? id = criteria.Id;
                if (criteria.Id > 0)
                {
                    await UpdateDeck(criteria);
                }
                else
                {
                    id = await CreateNewDeck(criteria);
                }

                return Ok(id);
            }
            catch (Exception ex)
            {
                return BadRequest($"An error occurred: {ex.Message}");
            }
        }

        private MtgCardDto[] RemoveCommanderAndCompanion(MtgCardDto[] deckList, params MtgCardDto[] cardsToRemove)
        {
            foreach (var card in cardsToRemove)
            {
                if (card != null)
                {
                    deckList = RemoveFirstOccurrence(deckList, card.Name);
                }
            }
            return deckList;
        }

        private static bool CanSaveDeckWithoutCards(SaveDeckCriteria criteria)
        {
            if (criteria.Commander1 != null || criteria.Commander2 != null || criteria.Companion != null)
                return true;

            string? formatName = criteria.Homebrew?.GameFormatName;
            if (string.IsNullOrWhiteSpace(formatName))
                return false;

            return !RequiresCommander(formatName);
        }

        private static bool RequiresCommander(string formatName)
        {
            return formatName.Equals("commander", StringComparison.OrdinalIgnoreCase)
                || formatName.Equals("brawl", StringComparison.OrdinalIgnoreCase)
                || formatName.Equals("historic brawl", StringComparison.OrdinalIgnoreCase)
                || formatName.Equals("oathbreaker", StringComparison.OrdinalIgnoreCase)
                || formatName.Equals("pauper commander", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<int> CreateNewDeck(SaveDeckCriteria criteria)
        {
            var userDeck = new UserDeck
            {
                DeckName = criteria.Name,
                UserFk = GetUserId(),
                DeckRuleCriteriaFk = criteria.Homebrew?.Id
            };

            var cards = new List<UserDeckCard>();

            AddCardIfNotNull(cards, criteria.Commander1, true, false);
            AddCardIfNotNull(cards, criteria.Commander2, true, false);
            AddCardIfNotNull(cards, criteria.Companion, false, true);

            foreach (var deckCard in criteria.DeckList)
            {
                cards.Add(new UserDeckCard
                {
                    DeckLocationFk = 1, // Library
                    MtgCardFk = deckCard.Id > 0 ? deckCard.Id : null,
                    ScryfallCardFk = deckCard.ScryfallCardFk

                });
            }

            userDeck.UserDeckCards = cards;

            // Clear the change tracker to avoid tracking issues
            _masterContext.ChangeTracker.Clear();

            _masterContext.UserDecks.Add(userDeck);
            await _masterContext.SaveChangesAsync();

            return userDeck.UserDeckPk;
        }

        private void AddCardIfNotNull(List<UserDeckCard> cards, MtgCardDto cardDto, bool isCommander, bool isCompanion)
        {
            if (cardDto != null)
            {
                cards.Add(new UserDeckCard
                {
                    IsCommander = isCommander,
                    IsCompanion = isCompanion,
                    DeckLocationFk = 1, // Library
                    ScryfallCardFk = cardDto.ScryfallCardFk,
                    MtgCardFk = cardDto.Id
                });
            }
        }

        private async Task<IActionResult> UpdateDeck(SaveDeckCriteria criteria)
        {
            try
            {
                var userId = GetUserId();
                var userDeck = await _masterContext.UserDecks
                    .Include(ud => ud.UserDeckCards)
                    .FirstOrDefaultAsync(ud => ud.UserDeckPk == criteria.Id);

                if (userDeck == null)
                {
                    return NotFound("Deck not found.");
                }

                if (userDeck.UserFk != userId)
                {
                    return Forbid("You are not authorized to update this deck.");
                }

                // Remove all existing UserDeckCards
                _masterContext.UserDeckCards.RemoveRange(userDeck.UserDeckCards);

                // Update deck details
                userDeck.DeckName = criteria.Name;
                userDeck.DeckRuleCriteriaFk = criteria.Homebrew?.Id;

                var cards = new List<UserDeckCard>();

                AddCardIfNotNull(cards, criteria.Commander1, true, false);
                AddCardIfNotNull(cards, criteria.Commander2, true, false);
                AddCardIfNotNull(cards, criteria.Companion, false, true);

                foreach (var deckCard in criteria.DeckList)
                {
                    cards.Add(new UserDeckCard
                    {
                        DeckLocationFk = 1, // Library
                        MtgCardFk = deckCard.Id > 0 ? deckCard.Id : null,
                        ScryfallCardFk = deckCard.ScryfallCardFk
                    });
                }

                userDeck.UserDeckCards = cards;

                await _masterContext.SaveChangesAsync();

                return Ok();
            }
            catch (Exception ex)
            {
                return BadRequest($"An error occurred: {ex.Message}");
            }
        }

        private MtgCardDto[] RemoveFirstOccurrence(MtgCardDto[] deckList, string cardName)
        {
            var index = Array.FindIndex(deckList, card => card.Name == cardName);
            if (index >= 0)
            {
                var list = deckList.ToList();
                list.RemoveAt(index);
                return list.ToArray();
            }
            return deckList;
        }

        private async Task<(List<(UserDeckCard DeckEntry, MtgCardDto Card)> ResolvedEntries, bool HasBackfillUpdates)> ResolveDeckEntriesAsync(List<UserDeckCard> deckEntries, List<MtgCardDto> cachedCards)
        {
            var cardsByScryfallFk = cachedCards
                .Where(x => x.ScryfallCardFk.HasValue)
                .GroupBy(x => x.ScryfallCardFk!.Value)
                .ToDictionary(g => g.Key, g => g.First());

            var legacyIds = deckEntries
                .Where(x => !x.ScryfallCardFk.HasValue && x.MtgCardFk.HasValue)
                .Select(x => x.MtgCardFk!.Value)
                .Distinct()
                .ToList();

            var legacyCardsById = legacyIds.Count == 0
                ? new Dictionary<int, MtgCard>()
                : await _masterContext.MtgCards
                    .AsNoTracking()
                    .Where(x => legacyIds.Contains(x.MtgCardPk))
                    .ToDictionaryAsync(x => x.MtgCardPk);

            var resolvedEntries = new List<(UserDeckCard DeckEntry, MtgCardDto Card)>();
            bool hasBackfillUpdates = false;

            foreach (var deckEntry in deckEntries)
            {
                MtgCardDto? resolvedCard = null;

                if (deckEntry.ScryfallCardFk.HasValue)
                {
                    cardsByScryfallFk.TryGetValue(deckEntry.ScryfallCardFk.Value, out resolvedCard);
                }

                if (resolvedCard == null && deckEntry.MtgCardFk.HasValue && legacyCardsById.TryGetValue(deckEntry.MtgCardFk.Value, out var legacyCard))
                {
                    resolvedCard = ResolveLegacyCard(legacyCard, cachedCards);
                    if (resolvedCard?.ScryfallCardFk != null)
                    {
                        deckEntry.ScryfallCardFk = resolvedCard.ScryfallCardFk;
                        hasBackfillUpdates = true;
                    }
                }

                if (resolvedCard != null)
                {
                    resolvedEntries.Add((deckEntry, resolvedCard));
                }
            }

            return (resolvedEntries, hasBackfillUpdates);
        }

        private static MtgCardDto? ResolveLegacyCard(MtgCard legacyCard, List<MtgCardDto> cachedCards)
        {
            var legacyName = legacyCard.Name?.Trim();
            var legacySet = legacyCard.Set?.Trim();
            var legacyNumber = legacyCard.Number?.Trim();
            var legacyId = legacyCard.Id?.Trim();
            var legacyMultiverseId = legacyCard.MultiverseId?.Trim();

            MtgCardDto? resolvedCard = null;

            if (!string.IsNullOrWhiteSpace(legacyId))
            {
                resolvedCard = PickPreferredPrinting(cachedCards.Where(x => string.Equals(x.MtgCardId, legacyId, StringComparison.OrdinalIgnoreCase)));
            }

            if (resolvedCard == null && !string.IsNullOrWhiteSpace(legacyMultiverseId))
            {
                resolvedCard = PickPreferredPrinting(cachedCards.Where(x => string.Equals(x.MultiverseId, legacyMultiverseId, StringComparison.OrdinalIgnoreCase)));
            }

            if (resolvedCard == null && !string.IsNullOrWhiteSpace(legacyName) && !string.IsNullOrWhiteSpace(legacySet) && !string.IsNullOrWhiteSpace(legacyNumber))
            {
                resolvedCard = PickPreferredPrinting(cachedCards.Where(x =>
                    string.Equals(x.Name, legacyName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(x.Set, legacySet, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(x.Number, legacyNumber, StringComparison.OrdinalIgnoreCase)));
            }

            if (resolvedCard == null && !string.IsNullOrWhiteSpace(legacyName) && !string.IsNullOrWhiteSpace(legacySet))
            {
                resolvedCard = PickPreferredPrinting(cachedCards.Where(x =>
                    string.Equals(x.Name, legacyName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(x.Set, legacySet, StringComparison.OrdinalIgnoreCase)));
            }

            if (resolvedCard == null && !string.IsNullOrWhiteSpace(legacyName))
            {
                resolvedCard = PickPreferredPrinting(cachedCards.Where(x => string.Equals(x.Name, legacyName, StringComparison.OrdinalIgnoreCase)));
            }

            return resolvedCard;
        }

        private static MtgCardDto? PickPreferredPrinting(IEnumerable<MtgCardDto> candidates)
        {
            var candidateList = candidates.ToList();
            if (candidateList.Count == 0)
                return null;

            return candidateList.FirstOrDefault(x => string.Equals(x.Lang, "en", StringComparison.OrdinalIgnoreCase))
                ?? candidateList.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.ImageUrl))
                ?? candidateList.First();
        }
    }

    public class GetUserDecksCriteria
    {

    }

    public class SaveDeckCriteria
    {
        public int? Id { get; set; }
        public string? Name { get; set; }
        public MtgCardDto? Commander1 { get; set; }
        public MtgCardDto? Commander2 { get; set; }
        public MtgCardDto? Companion {  get; set; }
        public HomebrewDto? Homebrew { get; set; }
        public MtgCardDto[]? DeckList { get; set; }
    }

    public class DeckImportData
    {
        public string? DeckList { get; set; }
        public bool? AllowPartialImport { get; set; }
        public int? DeckId { get; set; }          // Populated if importing into an existing deck
        public string? DeckName { get; set; }     // Required for new deck creation
        public MtgCardDto? Commander1 { get; set; }
        public MtgCardDto? Commander2 { get; set; }
        public MtgCardDto? Companion { get; set; }
        public HomebrewDto? Homebrew { get; set; }
    }

}
