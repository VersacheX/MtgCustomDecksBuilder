import { HttpClient } from '@angular/common/http';
import { Component, Inject, OnInit } from '@angular/core';
import { MatDialogRef, MAT_DIALOG_DATA } from '@angular/material/dialog';
import { Router } from '@angular/router';

@Component({
  selector: 'app-create-deck-modal',
  templateUrl: './create-deck-modal.component.html'
})
export class CreateDeckModalComponent implements OnInit {
  homebrews: any[] = [];
  selectedHomebrew: any | null = null;

  deckName: string = '';
  selectedCommander: any = null;
  selectedPartner: any = null;

  constructor(
    public dialogRef: MatDialogRef<CreateDeckModalComponent>,
    @Inject(MAT_DIALOG_DATA) public data: any,
    private http: HttpClient, 
    @Inject('BASE_URL') private baseUrl: string,
    private router: Router 
  ) {}

  ngOnInit(): void {
    this.loadHomebrews();
  }

  loadHomebrews(): void {
    const criteria = { IsMasterDefault: true };
    this.http.post<any[]>(this.baseUrl + 'Homebrew/GetHomebrewsByCriteria', criteria)
      .subscribe({
        next: (data) => this.homebrews = data,
        error: (err) => console.error('Failed to load homebrews', err)
      });
  }

  onCommanderSelected(commander: any) {
    this.selectedCommander = commander;
  }

  onPartnerSelected(partner: any) {
    this.selectedPartner = partner;
  }

  onHomebrewChange() {
    if (!this.requiresCommander()) {
      this.selectedCommander = null;
      this.selectedPartner = null;
    }
  }

  requiresCommander(): boolean {
    const formatName = (this.selectedHomebrew?.GameFormatName ?? this.selectedHomebrew?.gameFormatName ?? '').toLowerCase();
    const commanderFormats = ['commander', 'brawl', 'historic brawl', 'oathbreaker', 'pauper commander'];
    return commanderFormats.includes(formatName);
  }

  canSave(): boolean {
    if (!this.deckName)
      return false;

    return !this.requiresCommander() || !!this.selectedCommander;
  }

  SaveData() {
    let deckList: any[] = [];
    if (this.selectedCommander)
      deckList.push(this.selectedCommander);
    if (this.selectedPartner)
      deckList.push(this.selectedPartner);
    return this.http.post<any[]>(this.baseUrl + 'decks/Save', {
      "Id": null,
      "Name": this.deckName,
      "Homebrew": this.selectedHomebrew,
      "Commander1": this.selectedCommander,
      "Commander2": this.selectedPartner,
      "Companion": null,
      "DeckList": deckList
    });
  }

  onSave() {
    this.SaveData().subscribe(result => {
      this.dialogRef.close({ deckName: this.deckName, commander: this.selectedCommander, partner: this.selectedPartner });
      
      if (result) {
        // If result is an object with an id property, use result.id; otherwise, use result directly
        const id = typeof result === 'object' && result !== null && 'id' in result ? result.id : result;
        this.router.navigate(['/deck-builder', id]);
      }
    }, error => {
      console.log('Error details:', error);
    });

    //this.dialogRef.close({ deckName: this.deckName, commander: this.selectedCommander, partner: this.selectedPartner });
  }

  onCancel() {
    this.dialogRef.close();
  }
}
