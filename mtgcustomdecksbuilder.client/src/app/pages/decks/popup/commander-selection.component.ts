import { Component, Input, Inject, Output, EventEmitter, OnInit, OnChanges, SimpleChanges } from '@angular/core';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-commander-selection',
  templateUrl: './commander-selection.component.html',
  //styleUrls: ['./commander-selection.component.css']
})
export class CommanderSelectionComponent implements OnInit, OnChanges {
  @Input() homebrew: any;
  @Input() selectedCommander: any;
  @Input() selectedPartner: any;
  @Output() commanderSelected = new EventEmitter<any>();
  @Output() partnerSelected = new EventEmitter<any>();
  public possiblePartners: any[] = [];

  public commanders: any[] = [];

  constructor(private http: HttpClient, @Inject('BASE_URL') private baseUrl: string) {}

  ngOnInit() {
    this.loadCommanders();
  }

  ngOnChanges(changes: SimpleChanges) {
    if (changes.homebrew && !changes.homebrew.firstChange) {
      this.loadCommanders();
    }
  }

  loadCommanders() {
    this.http.post<any[]>(this.baseUrl + 'mtgcard/GetAllLegalCommanders', this.homebrew)
      .subscribe(result => {
        this.commanders = result;
      });
  }

  onCommanderChange(commander: any) {
    this.selectedCommander = commander;
    this.commanderSelected.emit(commander);

    const keywords = commander.Keywords || [];

    var partnerOptions = this.getPartnerOptions();
    if (partnerOptions && partnerOptions.length > 0) {
      this.possiblePartners = partnerOptions;
    } else {
      this.selectedPartner = null;
      this.partnerSelected.emit(null);
      this.possiblePartners = [];
    }

    console.log(this.possiblePartners);
  }

  onPartnerChange(partner: any) {
    this.selectedPartner = partner;
    this.partnerSelected.emit(partner);
  }

  getPartnerOptions(): any[] {
    const exclusive = this.findExclusivePartner();
    if (exclusive) return [exclusive];
    if (this.isFriendsForever(this.selectedCommander)) return this.getFriendsForeverOptions();
    if (this.isBackground(this.selectedCommander)) return this.getBackgroundCommanderOptions();
    if (this.isBackgroundCommander(this.selectedCommander.Text.toLowerCase())) return this.getBackgroundOptions();
    if (this.isPartnerCharacterSelect(this.selectedCommander)) return this.getPartnerCharacterSelectOptions();
    if (this.isGenericPartner(this.selectedCommander)) return this.getGenericPartners();

    return null;
  }

  findExclusivePartner(): any | null {
    if (!this.selectedCommander || !this.selectedCommander.Name) return null;
    const partnerText = `Partner with ${this.selectedCommander.Name}`;
    return this.commanders.find(card =>
      card.Text && card.Text.indexOf(partnerText) >= 0
    ) || null;
  }

  isGenericPartner(card: any): boolean {
    return card.Keywords.some((kw: string) => kw.toLowerCase() === 'partner') &&
            !card.Keywords.some((kw: string) => kw.toLowerCase() === 'partner with')
  }

  getGenericPartners(): any[] {
    if (!this.selectedCommander) return [];
    return this.commanders.filter(card =>
      card !== this.selectedCommander &&
      card.Keywords &&
      this.isGenericPartner(card)
      //card.Oracle_Text &&
      //card.Oracle_Text.includes('Partner') &&
      //!card.Oracle_Text.includes('Partner with')
    );
  }

  isBackgroundCommander(text: any): boolean {
    const backgroundText = 'choose a background';
    if (typeof text === 'string') {
      return text.indexOf(backgroundText) >= 0;
    }
    return false;
  }

  isBackground(card: any) {
    var isBg = (card.SubTypes?.toLowerCase().indexOf('background') ?? -1) >= 0;
    
    return isBg;
  }

  isFriendsForever(card: any) {
    return card.Keywords?.some((kw: string) => kw.toLowerCase() === 'friends forever') ?? false;
  }

  isPartnerCharacterSelect(card: any) {
    return card.Text?.toLowerCase().indexOf('partner—character select') >= 0;
  }

  getBackgroundCommanderOptions(): any[] {
    if (!this.selectedCommander || !this.selectedCommander.Name) return null;
    
    return this.commanders.filter(card =>
      card.Text && this.isBackgroundCommander(card.Text.toLowerCase())
    ) || null;
  }

  getPartnerCharacterSelectOptions(): any[] {
    if (!this.selectedCommander) return null;
    return this.commanders.filter(card =>
      card !== this.selectedCommander &&
      this.isPartnerCharacterSelect(card));
  }

  getFriendsForeverOptions(): any[] {
    if (!this.selectedCommander) return null;
    return this.commanders.filter(card =>
      card !== this.selectedCommander &&
      this.isFriendsForever(card));
  }

  getBackgroundOptions(): any[] {
    if (!this.selectedCommander) return null;
    return this.commanders.filter(card =>
      card !== this.selectedCommander &&
      this.isBackground(card));
  }

  getCardImageUrl(card: any): string {
    if (card.ImageUrl) {
      return card.ImageUrl;
    }
    if (Array.isArray(card.ScryfallCardFaces) && card.ScryfallCardFaces.length > 0) {
      console.log(card.ScryfallCardFaces);
      return card.ScryfallCardFaces[0]?.Image_Uris?.Normal || '';
    }
    return '';
  }
}
