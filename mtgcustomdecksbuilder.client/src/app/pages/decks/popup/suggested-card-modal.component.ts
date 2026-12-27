import { Component, Inject, EventEmitter, Output } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';

@Component({
  selector: 'app-suggested-card-modal',
  templateUrl: './suggested-card-modal.component.html',
  styleUrls: ['./suggested-card-modal.component.css']
})
export class SuggestedCardModalComponent {
  @Output() cardSelected = new EventEmitter<any>();
  public orderedGroups: Record<string, any[]>;

  public typeOrder = [];

  constructor(
    public dialogRef: MatDialogRef<SuggestedCardModalComponent>,
    @Inject(MAT_DIALOG_DATA) public data: { cards: any }
  ) {
    const dat = data.cards;
    console.log(dat);    
    this.typeOrder = dat.EdhrecNodes;
    this.orderedGroups = dat.Groups;
    //this.setdeckListData(data.cards);
  }

  selectCard(card: any) {
    // Find the group containing the card and remove it
    for (const groupKey of Object.keys(this.orderedGroups)) {
      const group = this.orderedGroups[groupKey];
      const index = group.indexOf(card);
      if (index > -1) {
        group.splice(index, 1); // Remove the card from the group
        break; // Card found and removed, exit loop
      }
    }

    this.cardSelected.emit(card);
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
