import { Component, Inject } from '@angular/core';
import { MatDialogRef, MAT_DIALOG_DATA } from '@angular/material/dialog';

@Component({
  selector: 'app-create-deck-modal',
  templateUrl: './create-deck-modal.component.html'
})
export class CreateDeckModalComponent {
  deckName: string = '';
  selectedCommander: any = null;
  selectedPartner: any = null;

  constructor(
    public dialogRef: MatDialogRef<CreateDeckModalComponent>,
    @Inject(MAT_DIALOG_DATA) public data: any
  ) {}

  onCommanderSelected(commander: any) {
    this.selectedCommander = commander;
  }

  onPartnerSelected(partner: any) {
    this.selectedPartner = partner;
  }

  onSave() {
    this.dialogRef.close({ deckName: this.deckName, commander: this.selectedCommander, partner: this.selectedPartner });
  }

  onCancel() {
    this.dialogRef.close();
  }
}
