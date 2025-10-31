import { Component, Inject } from '@angular/core';
import { MatDialogRef, MAT_DIALOG_DATA } from '@angular/material/dialog';

@Component({
  selector: 'app-commander-selection-modal',
  templateUrl: './commander-selection-modal.component.html'
})
export class CommanderSelectionModalComponent {
  selectedCommander: any;
  selectedPartner: any;

  constructor(
    public dialogRef: MatDialogRef<CommanderSelectionModalComponent>,
    @Inject(MAT_DIALOG_DATA) public data: any
  ) {
    this.selectedCommander = data.selectedCommander;
    this.selectedPartner = data.selectedPartner;
  }

  onCommanderSelected(commander: any) {
    this.selectedCommander = commander;
  }

  onPartnerSelected(partner: any) {
    this.selectedPartner = partner;
  }

  confirm() {
    this.dialogRef.close({
      commander: this.selectedCommander,
      partner: this.selectedPartner
    });
  }

  cancel() {
    this.dialogRef.close();
  }
}
