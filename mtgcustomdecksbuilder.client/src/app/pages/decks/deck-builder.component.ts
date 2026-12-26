import { /*ChangeDetectorRef,*/ Component, Inject, OnInit, ViewChild } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute } from '@angular/router';
import { DetailComponent } from '../../_controls/detail-component.component';
import { MatTable } from '@angular/material/table';
import { MatPaginator } from '@angular/material/paginator';
import { MatSort, Sort } from '@angular/material/sort';
import { MatTableDataSource } from '@angular/material/table';
import { MatDialog } from '@angular/material/dialog';
import { CardDetailsDialog } from './popup/card-detail-dialog.component';
import { SuggestedCardModalComponent } from './popup/suggested-card-modal.component';
import { ExistingComboModalComponent } from './popup/existing-combo-modal.component';
import { SuggestedComboModalComponent } from './popup/suggested-combo-modal.component';
import { SearchCardsComponent } from '../search-cards/search-cards.component';
import { CommanderSelectionModalComponent } from './popup/commander-selection-modal.component';
//import { CreateDeckModalComponent } from './popup/create-deck-modal.component';

@Component({
  selector: 'app-deck-builder',
  templateUrl: './deck-builder.component.html',
  styleUrls: ['./deck-builder.component.css']
})
export class DeckBuilderComponent extends DetailComponent implements OnInit {
  @ViewChild(MatPaginator) paginator: MatPaginator;
  @ViewChild(MatTable) table: MatTable<any>;
  @ViewChild(MatSort) sharedSort: MatSort;

  public selectedHomebrew: any = null;
  public selectedCommander: any = null;
  public selectedCommander2: any = null;
  public selectedCompanion: any = null;
  public rawMtgCardData: any[];
  public deckName: string = '';

  public deckImportData: any = {};
  public homebrews: any;
  public dataSources: { [key: string]: MatTableDataSource<any> } = {};
  public orderedGroups: Record<string, any[]>;

  public showImportTable: boolean = false;
  public showExportTable: boolean = false;
  public exportedData: string = '';
  public addPlusEnabled: boolean = false;

  public displayedColumns: string[] = ['name', 'count', 'set', 'manaCost', /*'synergy',*/ 'actions'];
  public typeOrder = [
    'battle', 'planeswalker', 'creature', 'sorcery', 'instant',
    'artifact', 'enchantment', 'land'
  ];

  public showCommanderPopup: boolean = false;

  constructor(private http: HttpClient, @Inject('BASE_URL') private baseUrl: string, public Route: ActivatedRoute, /*private changeDetectorRef: ChangeDetectorRef,*/ public dialog: MatDialog) {
    super(Route);
  } 

  //override CreateData() {
  //  const dialogRef = this.dialog.open(CreateDeckModalComponent, {
  //    width: '500px',
  //    data: { homebrew: null }
  //  });

  //  dialogRef.afterClosed().subscribe(result => {
  //    if (result) {
  //      this.deckName = result.deckName;
  //      this.selectedCommander = result.commander;
  //      this.selectedCommander2 = result.partner;
  //    }
  //  });
  //}

  override GetData() {
    this.http.get<any>(this.baseUrl + 'decks/GetById/' + this.BusinessObjectId).subscribe(result => {

      console.log(result.Homebrew);
      this.selectedHomebrew = result.Homebrew;
      this.selectedCommander = result.Commander1;
      this.selectedCommander2 = result.Commander2;
      this.selectedCompanion = result.Companion;
      this.deckName = result.Name;
      this.setdeckListData(result.DeckList);
  
    }, error => console.error(error));
  }

  override LoadControlsData() {
    this.http.get<any[]>(this.baseUrl + 'homebrew/GetAllHomebrews').subscribe(result => {
      this.homebrews = result;

    }, error => console.error(error));
  }

  ImportDeck() {
    this.toggleImportTable();

    const importPayload = {
      DeckList: this.deckImportData.DeckList,
      DeckId: this.BusinessObjectId > 0 ? this.BusinessObjectId : null,
      DeckName: this.deckName || 'Imported Deck',
      Commander1: this.selectedCommander,
      Commander2: this.selectedCommander2,
      Companion: this.selectedCompanion,
      Homebrew: this.selectedHomebrew
    };

    this.http.post<number>(this.baseUrl + 'decks/Import', importPayload).subscribe(savedDeckId => {
      this.BusinessObjectId = savedDeckId;

      this.http.get<any>(this.baseUrl + 'decks/GetById/' + savedDeckId).subscribe(result => {
        this.selectedHomebrew = result.Homebrew;
        this.selectedCommander = result.Commander1;
        this.selectedCommander2 = result.Commander2;
        this.selectedCompanion = result.Companion;
        this.deckName = result.Name;
        this.setdeckListData(result.DeckList);
      }, error => console.error('Error loading imported deck:', error));

    }, error => {
      console.error('Error importing deck:', error);
      alert('An error occurred while importing the deck. Please try again.');
    });
  }

  groupAndOrderCardsByType(cards: any[]): Record<string, any[]> {
    const stackedCards = this.buildDeckStacks(cards);
    const groups: Record<string, any[]> = {};

    stackedCards.forEach(card => {
      const types = card.Types.split(',').map(type => type.trim().toLowerCase());
      let primaryType = types[0];

      if (types.includes('land')) {
        primaryType = 'land';
      } else if (types.includes('creature')) {
        primaryType = 'creature';
      } else if (types.includes('artifact')) {
        primaryType = 'artifact';
      } else if (types.includes('battle')) {
        primaryType = 'battle';
      } else if (types.includes('planeswalker')) {
        primaryType = 'planeswalker';
      } else if (types.includes('sorcery')) {
        primaryType = 'sorcery';
      } else if (types.includes('instant')) {
        primaryType = 'instant';
      } else if (types.includes('enchantment')) {
        primaryType = 'enchantment';
      }

      if (!groups[primaryType]) {
        groups[primaryType] = [];
      }

      groups[primaryType].push(card);
    });

    // Sort the groups based on the specified order
    const orderedGroups: Record<string, any[]> = {};
    this.typeOrder.forEach(type => {
      if (groups[type]) {
        orderedGroups[type] = groups[type];
      }
    });

    // Add any remaining groups that are not in the specified order
    Object.keys(groups).forEach(type => {
      if (!orderedGroups[type]) {
        orderedGroups[type] = groups[type];
      }
    });

    return orderedGroups;
  }

  buildDeckStacks(cards: any[]): any[] {
    const stacks = new Map<string, any>();

    cards.forEach(card => {
      const key = (card.Name ?? '').toLowerCase();
      if (!key) return;

      if (!stacks.has(key)) {
        stacks.set(key, {
          ...card,
          Count: 1,
          StackCards: [card]
        });
      } else {
        const existing = stacks.get(key);
        existing.Count += 1;
        existing.StackCards.push(card);
      }
    });

    return Array.from(stacks.values());
  }

  GetDeckColorIdentity() {
    let identity: string[] = [];

    if (!this.selectedCommander && !this.selectedCommander2) {
      identity = ['W', 'U', 'B', 'R', 'G'];
    }

    if (this.selectedCommander) {
      identity.push(...this.selectedCommander.ColorIdentity.split(','));
    }

    if (this.selectedCommander2) {
      const commander2Identities = this.selectedCommander2.ColorIdentity.split(',');
      commander2Identities.forEach(id => {
        if (!identity.includes(id)) {
          identity.push(id);
        }
      });
    }

    return identity;
  }

  IsCardLegal(card: any) {
    if (this.getStackCount(card) > this.getMaxCopiesAllowed(card))
      return false;

    if (this.selectedCommander || this.selectedCommander2 || !card.ColorIdentity || card.ColorIdentity === '') {
      let identity: string[] = [];

      if (!this.selectedCommander && !this.selectedCommander2) {
        identity = ['W', 'U', 'B', 'R','G'];
      }

      if (this.selectedCommander) {
        identity.push(...this.selectedCommander.ColorIdentity.split(','));
      }

      if (this.selectedCommander2) {
        const commander2Identities = this.selectedCommander2.ColorIdentity.split(',');
        commander2Identities.forEach(id => {
          if (!identity.includes(id)) {
            identity.push(id);
          }
        });
      }

      const cardIdentities = card.ColorIdentity.split(',');
      if (!cardIdentities.every(cardColor => cardColor == '' || identity.includes(cardColor))) {
        return false;
      }
    }


    if (this.selectedHomebrew) {
      const allowedSets = this.selectedHomebrew.AllowedSets || [];
      const setTypes = this.selectedHomebrew.SetTypes || [];
      const formatName = this.selectedHomebrew.GameFormatName;

      const isLegalInFormat = card.MtgCardLegalities.some(legality => legality.Format === formatName && legality.Legality.toLowerCase() === 'legal');

      let hasValidSetType = true;
      let isInAllowedSet = true;

      if (allowedSets.length > 0) {
        // Condition 2: Set Type
        hasValidSetType = allowedSets.some(allowedSet => card.MtgCardSets && card.MtgCardSets.some(cardSet => cardSet.SetType === allowedSet.Type));

        // Condition 3: Allowed Sets
        isInAllowedSet = allowedSets.some(allowedSet => card.MtgCardSets && card.MtgCardSets.some(cardSet => cardSet.ScryfallId === allowedSet.ScryfallId));
      }

      // Combine conditions using bitwise AND
      if (!(isLegalInFormat && hasValidSetType && isInAllowedSet))
        return false;
    }

    return true;
  }

  RemoveCard(card: any) {
    const index = this.rawMtgCardData.findIndex(x =>
      (x.Name ?? '').toLowerCase() === (card.Name ?? '').toLowerCase()
      && (x.ScryfallCardFk ?? null) === (card.ScryfallCardFk ?? null));

    const removeIndex = index >= 0
      ? index
      : this.rawMtgCardData.findIndex(x => (x.Name ?? '').toLowerCase() === (card.Name ?? '').toLowerCase());

    if (removeIndex > -1) {
      const updatedData = this.rawMtgCardData.slice();
      updatedData.splice(removeIndex, 1);
      this.setdeckListData(updatedData);
    } else {
      console.log('Card not found in mtgCards');
    }
  }

  RemoveAllCards(card: any) {
    const cardName = (card.Name ?? '').toLowerCase();
    const updatedData = this.rawMtgCardData.filter(x => (x.Name ?? '').toLowerCase() !== cardName);
    this.setdeckListData(updatedData);
  }

  AddCardFromStack(card: any) {
    if (!this.rawMtgCardData)
      this.rawMtgCardData = [];

    const updatedData = this.rawMtgCardData.slice();
    updatedData.push(card?.StackCards?.[0] ?? card);
    this.setdeckListData(updatedData);
  }

  ToggleAddPlus() {
    this.addPlusEnabled = !this.addPlusEnabled;
  }

  canHaveUnlimitedCopies(card: any): boolean {
    const superTypes = (card?.SuperTypes ?? '')
      .split(',')
      .map(x => x.trim().toLowerCase());

    if (superTypes.includes('basic'))
      return true;

    const text = (card?.Text ?? '').toLowerCase();
    return text.includes('any number of cards named');
  }

  getMaxCopiesAllowed(card: any): number {
    if (this.canHaveUnlimitedCopies(card))
      return Number.MAX_SAFE_INTEGER;

    const text = (card?.Text ?? '').toLowerCase();
    const explicitLimitMatch = text.match(/up to (\w+) cards named/i);
    if (explicitLimitMatch && explicitLimitMatch[1]) {
      const numberWordMap: Record<string, number> = {
        one: 1,
        two: 2,
        three: 3,
        four: 4,
        five: 5,
        six: 6,
        seven: 7,
        eight: 8,
        nine: 9,
        ten: 10
      };

      const word = explicitLimitMatch[1].toLowerCase();
      const numeric = Number.parseInt(word, 10);
      if (!Number.isNaN(numeric))
        return numeric;

      if (numberWordMap[word])
        return numberWordMap[word];
    }

    const formatName = (this.selectedHomebrew?.GameFormatName ?? '').toLowerCase();
    const singletonFormats = ['commander', 'brawl', 'oathbreaker', 'historic brawl', 'pauper commander'];
    return singletonFormats.includes(formatName) ? 1 : 4;
  }

  getTypeCardCount(type: string): number {
    if (!this.orderedGroups || !this.orderedGroups[type])
      return 0;

    return this.orderedGroups[type].reduce((sum, item) => sum + (item.Count ?? 1), 0);
  }

  getDeckCardTotal(): number {
    return this.rawMtgCardData?.length ?? 0;
  }

  getStackCount(card: any): number {
    return card?.Count ?? 1;
  }

  getPrintingBreakdown(card: any): string {
    const stackCards = card?.StackCards ?? [];
    if (stackCards.length <= 1)
      return '';

    const grouped = new Map<string, number>();

    stackCards.forEach(stackCard => {
      const set = stackCard?.Set ?? '?';
      const number = stackCard?.Number ?? '?';
      const label = `${set.toUpperCase()} #${number}`;
      grouped.set(label, (grouped.get(label) ?? 0) + 1);
    });

    return Array.from(grouped.entries())
      .map(([label, count]) => `${label} x${count}`)
      .join(' • ');
  }

  getAddPlusLabel(): string {
    return this.addPlusEnabled ? 'Add+ On' : 'Add+';
  }

  openCardDetails(card: any): void {
    const baseCard = card?.StackCards?.[0] ?? card;
    const dialogRef = this.dialog.open(CardDetailsDialog, {
      width: '600px',
      data: {
        card: baseCard,
        stackCards: card?.StackCards ?? [baseCard]
      }
    });

    const instance = dialogRef.componentInstance;
    instance.cardChanged.subscribe((payload: any) => {
      const updatedCard = payload?.updatedCard ?? payload;
      const quantity = Math.max(1, payload?.quantity ?? 1);
      const stackName = ((payload?.stackName ?? card?.Name ?? '') as string).toLowerCase();

      let replaced = 0;
      const updatedDeck = this.rawMtgCardData.slice();
      for (let i = 0; i < updatedDeck.length && replaced < quantity; i++) {
        if (((updatedDeck[i]?.Name ?? '') as string).toLowerCase() === stackName) {
          updatedDeck[i] = updatedCard;
          replaced++;
        }
      }

      if (replaced > 0) {
        this.setdeckListData(updatedDeck);
      }
    });
  }

  handleSelectedCard(card: any) {
    if (!this.rawMtgCardData)
      this.rawMtgCardData = [];

    const updatedData = this.rawMtgCardData.slice();
    updatedData.push(card);
    this.setdeckListData(updatedData);
  }

  setdeckListData(data) {
    this.rawMtgCardData = data;
    this.orderedGroups = this.groupAndOrderCardsByType(this.rawMtgCardData);
    this.updateDataSources();

  }

  updateDataSources() {
    for (let type in this.orderedGroups) {
      this.dataSources[type] = new MatTableDataSource(this.orderedGroups[type]);
      this.dataSources[type].sortingDataAccessor = (item, property) => {
        switch (property) {
          case 'name': return item.Name.toLowerCase();
          case 'count': return item.Count ?? 1;
          case 'manaCost': return item.Cmc;
          default: return item[property];
        }
      };
      this.dataSources[type].sort = this.sharedSort;
    }
  }

  showEdhrecSuggestions() {
    this.GetEdhrecCards().subscribe(result => {
      this.openSuggestedCardModal(result);

    }, error => {
      console.log('Error details:', error);
    });
  }

  GetEdhrecCards() {
    return this.http.post<any[]>(this.baseUrl + 'edhrec/GetSuggestedCardsByCriteria', { "CommanderName": this.selectedCommander.Name, "CommanderName2": this.selectedCommander2?.Name, "Homebrew": this.selectedHomebrew, "MtgCards": this.rawMtgCardData });
  }

  openSuggestedCardModal(cards: any[]) {
    const dialogRef = this.dialog.open(SuggestedCardModalComponent, {
      width: '80vw',
      data: { cards }
    });

    const instance = dialogRef.componentInstance;
    instance.cardSelected.subscribe((selectedCard: any) => {
      this.handleSelectedCard(selectedCard);
    });
  }

  showExistingCombos() {
    this.http.post<any[]>(this.baseUrl + 'spellbook/GetIncludedCombos', { "MtgCards": this.rawMtgCardData }).subscribe(result => {
      if (result)
        this.openExistingComboModal(result);

    }, error => {
      console.log('Error details:', error);
    });
  }

  openExistingComboModal(combos: any[]) {
    const dialogRef = this.dialog.open(ExistingComboModalComponent, {
      width: '40vw',
      data: { combos }
    });

    const instance = dialogRef.componentInstance;
  }

  showComboSuggestions() {
    this.GetSpellbookCards().subscribe(result => {
      if (result)
        this.openSuggestedComboModal(result);

    }, error => {
      console.log('Error details:', error);
    });
  }

  openSuggestedComboModal(combos: any[]) {
    let deckList = this.rawMtgCardData;
    const dialogRef = this.dialog.open(SuggestedComboModalComponent, {
      width: '40vw',
      data: { combos, deckList }
    });

    const instance = dialogRef.componentInstance;
    instance.cardSelected.subscribe((selectedCard: any) => {
      this.handleSelectedCard(selectedCard);
    });
  }

  openAdvancedSearchModal() {
    let deckList = this.rawMtgCardData;
    let homebrew = this.selectedHomebrew;
    let colorIdentity = this.GetDeckColorIdentity();
    const dialogRef = this.dialog.open(SearchCardsComponent, {
      width: '80vw',
      data: { homebrew, deckList, colorIdentity }
    });

    const instance = dialogRef.componentInstance;
    instance.cardSelected.subscribe((selectedCard: any) => {
      this.handleSelectedCard(selectedCard);
    });
  }

  GetSpellbookCards() {
    return this.http.post<any[]>(this.baseUrl + 'spellbook/GetSuggestedCardsByCriteria', { "Homebrew": this.selectedHomebrew, "MtgCards": this.rawMtgCardData });
  }

  SetCardAsCommander(card: any) {
    this.selectedCommander = card;
  }

  SetCardAsPartner(card: any) {
    this.selectedCommander2 = card;
  }

  private syncSingleCommanderInDeck(oldCard: any, newCard: any) {
    const oldId = oldCard?.ScryfallCardFk ?? null;
    const newId = newCard?.ScryfallCardFk ?? null;

    if (oldId != null && newId != null && oldId === newId)
      return;

    const updatedDeck = (this.rawMtgCardData ?? []).slice();
    const oldIndex = this.findDeckCardIndex(updatedDeck, oldCard);

    if (oldIndex >= 0) {
      if (newCard) {
        updatedDeck[oldIndex] = newCard;
      } else {
        updatedDeck.splice(oldIndex, 1);
      }
    } else if (newCard) {
      const newIndex = this.findDeckCardIndex(updatedDeck, newCard);
      if (newIndex < 0)
        updatedDeck.push(newCard);
    }

    this.setdeckListData(updatedDeck);
  }

  private findDeckCardIndex(deck: any[], card: any): number {
    if (!card)
      return -1;

    const cardFk = card?.ScryfallCardFk ?? null;
    if (cardFk != null) {
      const byFkIndex = deck.findIndex(x => (x?.ScryfallCardFk ?? null) === cardFk);
      if (byFkIndex >= 0)
        return byFkIndex;
    }

    const cardName = (card?.Name ?? '').toLowerCase();
    if (!cardName)
      return -1;

    return deck.findIndex(x => ((x?.Name ?? '') as string).toLowerCase() === cardName);
  }

  isLegendaryCreature(card: any): boolean {
    const types = card.Types.toLowerCase().split(',').map(type => type.trim());
    const supertypes = card.SuperTypes.toLowerCase().split(',').map(supertype => supertype.trim());

    return supertypes.includes('legendary') && types.includes('creature');
  }

  canBeCommander(card: any): boolean {
    const types = card.Types.toLowerCase().split(',').map(type => type.trim());
    const supertypes = card.SuperTypes.toLowerCase().split(',').map(supertype => supertype.trim());

    if (supertypes.includes('legendary') && types.includes('creature')) return true;
    if (supertypes.includes('legendary') && types.includes('planeswalker') && card.Text.indexOf("can be your commander") > -1) return true;
    if (supertypes.includes('legendary') && card.Power > 0 && card.Toughness > 0) return true;

    return false;
  }

  toggleImportTable() {
    this.showImportTable = !this.showImportTable;
  }

  toggleExportTable() {
    this.showExportTable = !this.showExportTable;
    if (this.showExportTable) {
      this.exportedData = this.generateExportData();
    }
  }

  generateExportData(): string {
    const grouped = new Map<string, { card: any; count: number }>();

    this.rawMtgCardData.forEach(card => {
      const key = `${card.Name}|${card.Set}|${card.Number}|${card.Lang}`;
      const existing = grouped.get(key);
      if (existing) {
        existing.count++;
      } else {
        grouped.set(key, { card, count: 1 });
      }
    });

    return Array.from(grouped.values())
      .map(x => this.createOriginalString(x.card, x.count))
      .join('\n');
  }

  createOriginalString(card: any, count: number): string {
    return `${count} ${card.Name} (${card.Set}) ${card.Number}`;
  }

  ripDeckImages() {
    this.http.get(this.baseUrl + 'decks/GetDeckImagesZip/' + this.BusinessObjectId, { responseType: 'blob' })
      .subscribe((response: Blob) => {
        const url = window.URL.createObjectURL(response);
        const a = document.createElement('a');
        a.href = url;
        a.download = `deck_${this.BusinessObjectId}.zip`;
        a.click();
        window.URL.revokeObjectURL(url);
      }, error => {
        console.error('Error downloading the zip file', error);
      });
  }

  getCardImageUrl(card: any): string {
    if (card.ImageUrl) {
      return card.ImageUrl;
    }
    if (Array.isArray(card.ScryfallCardFaces) && card.ScryfallCardFaces.length > 0) {
      return card.ScryfallCardFaces[0]?.Image_Uris?.Normal || '';
    }
    return '';
  }

  override ValidateSaveData() {
    return true;
  }

  override SaveData() {
    this.http.post<any[]>(this.baseUrl + 'decks/Save', {
      "Id": this.BusinessObjectId,
      "Name": this.deckName,
      "Homebrew": this.selectedHomebrew,
      "Commander1": this.selectedCommander,
      "Commander2": this.selectedCommander2,
      "Companion": this.selectedCompanion,
      "DeckList": this.rawMtgCardData
    }).subscribe(result => {      

    }, error => {
      console.log('Error details:', error);
    });
  }

  openCommanderSelectionModal() {
    const dialogRef = this.dialog.open(CommanderSelectionModalComponent, {
      width: '400px',
      data: {
        homebrew: this.selectedHomebrew,
        selectedCommander: this.selectedCommander,
        selectedPartner: this.selectedCommander2
      }
    });

    dialogRef.afterClosed().subscribe(result => {
      if (result) {
        this.syncSingleCommanderInDeck(this.selectedCommander, result.commander);
        this.syncSingleCommanderInDeck(this.selectedCommander2, result.partner);
        this.SetCardAsCommander(result.commander);
        this.SetCardAsPartner(result.partner);
      }
    });
  }
}
