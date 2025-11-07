import { HttpClient } from '@angular/common/http';
import { Component, EventEmitter, Inject, OnInit, Output } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';

@Component({
  selector: 'card-detail-dialog',
  templateUrl: './card-detail-dialog.component.html',
  styleUrls: ['./card-detail-dialog.component.css']
})
export class CardDetailsDialog implements OnInit {
  @Output() cardChanged = new EventEmitter<any>();

  printings: any[] = [];
  selectedSet: any | undefined;
  selectedLanguage: any | undefined;
  availableLanguages: any[] = [];

  constructor(
    public dialogRef: MatDialogRef<CardDetailsDialog>,
    @Inject(MAT_DIALOG_DATA) public data: any,
    private http: HttpClient,
    @Inject('BASE_URL') private baseUrl: string
  ) {
  }

  ngOnInit(): void {
    this.LoadPrintings();
    
  }

  LoadPrintings() :void {
    this.http.post<any[]>(this.baseUrl + 'MtgCard/GetDistinctPrintingsForCard', {
      card: this.data
    }).subscribe(printings => {
      this.printings = printings;
      // Set initial selectedSet and selectedLanguage
      this.selectedSet = this.printings.find((set: any) => set.Set === this.data.Set);
      this.selectedLanguage = this.data.Lang;
      if (this.selectedSet) {
        this.onSetChange(this.data);
      }
    });
  }

  onNoClick(): void {
    this.dialogRef.close();
  }

  onLanguageChange(selectedCard: any) {
    this.data = selectedCard;
    this.cardChanged.emit(this.data);

    this.LoadPrintings();
  }

  onSetChange(selectedCard: any): void {    
    this.data = selectedCard;
    this.cardChanged.emit(this.data);

    this.selectedLanguage = undefined;
    this.http.post<any[]>(this.baseUrl + 'MtgCard/GetAvailableLanguageOptionsForPrinting', {
      printing: selectedCard
    }).subscribe(cards => {
      this.availableLanguages = cards;

      const curLang = this.data.Lang;
      let printingForLang = cards.find(c => c.Lang === curLang);

      if (printingForLang) {
        this.selectedLanguage = printingForLang;
      }
      else {
        this.selectedLanguage = this.availableLanguages[0];
      }
    });
  }

  getLegalMtgCardLegalities(): any[] {
    return this.data?.MtgCardLegalities?.filter(l => l.Legality?.toLowerCase() === 'legal') ?? [];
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
}
