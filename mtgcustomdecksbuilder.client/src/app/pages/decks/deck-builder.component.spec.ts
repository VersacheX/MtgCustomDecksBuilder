import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DeckBuilderComponent } from './deck-builder.component';
import { HttpClientTestingModule } from '@angular/common/http/testing';
import { MatDialogModule } from '@angular/material/dialog';
import { ActivatedRoute } from '@angular/router';
import { of } from 'rxjs';
import { CardSearchDropdownComponent } from '../../_controls/pageControls/card-search-dropdown.component'; // adjust path if needed
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { BrowserAnimationsModule } from '@angular/platform-browser/animations';

describe('DeckBuilderComponent', () => {
  let component: DeckBuilderComponent;
  let fixture: ComponentFixture<DeckBuilderComponent>;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      declarations: [
        DeckBuilderComponent,
        CardSearchDropdownComponent
      ],
      imports: [
        HttpClientTestingModule,
        MatDialogModule,
        MatFormFieldModule,
        MatInputModule,
        MatSelectModule,
        FormsModule,
        ReactiveFormsModule,
        BrowserAnimationsModule
      ],
      providers: [
        {
          provide: ActivatedRoute,
          useValue: {
            params: of({}),
            queryParams: of({}),
            snapshot: {
              params: {},
              queryParams: {}
            }
          }
        },
        { provide: 'BASE_URL', useValue: 'http://localhost/' }
      ]
    });

    TestBed.overrideComponent(DeckBuilderComponent, {
      set: { template: '' }
    });

    await TestBed.compileComponents();

    fixture = TestBed.createComponent(DeckBuilderComponent);
    component = fixture.componentInstance;
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should group and order cards by type', () => {
    const cards = [
      { Types: 'Creature', Name: 'Card1' },
      { Types: 'Land', Name: 'Card2' }
    ];
    const result = component.groupAndOrderCardsByType(cards);
    expect(result['creature'].length).toBe(1);
    expect(result['land'].length).toBe(1);
  });

  it('should get deck color identity', () => {
    component.selectedCommander = { ColorIdentity: 'W,U' };
    component.selectedCommander2 = { ColorIdentity: 'B' };
    const identity = component.GetDeckColorIdentity();
    expect(identity).toContain('W');
    expect(identity).toContain('U');
    expect(identity).toContain('B');
  });

  it('should check if card is legal', () => {
    component.selectedCommander = { ColorIdentity: 'W,U' };
    component.selectedHomebrew = {
      AllowedSets: [{ Id: 1, Type: 'core', ScryfallId: 123 }],
      SetTypes: [],
      GameFormatName: 'Commander'
    };
    const card = {
      ColorIdentity: 'W,U',
      MtgCardLegalities: [{ Format: 'Commander', Legality: 'Legal' }],
      MtgCardSets: [{ SetType: 'core', MtgSetFk: 1, ScryfallId: 123 }]
    };
    expect(component.IsCardLegal(card)).toBeTrue();
  });

  it('should remove a card', () => {
    const card = { Name: 'Test' };
    component.rawMtgCardData = [card];
    spyOn(component, 'setdeckListData');
    component.RemoveCard(card);
    expect(component.setdeckListData).toHaveBeenCalled();
  });

  it('should handle selected card', () => {
    const card = { Name: 'Test' };
    component.rawMtgCardData = [];
    spyOn(component, 'setdeckListData');
    component.handleSelectedCard(card);
    expect(component.setdeckListData).toHaveBeenCalled();
  });

  it('should set deck list data', () => {
    const data = [{ Name: 'Test' }];
    spyOn(component, 'groupAndOrderCardsByType').and.returnValue({ creature: data });
    spyOn(component, 'updateDataSources');
    component.setdeckListData(data);
    expect(component.rawMtgCardData).toEqual(data);
    expect(component.updateDataSources).toHaveBeenCalled();
  });

  it('should update data sources', () => {
    component.orderedGroups = { creature: [{ Name: 'Test', Cmc: 1 }] };
    component.sharedSort = null;
    component.updateDataSources();
    expect(component.dataSources['creature']).toBeDefined();
  });

  it('should toggle import table', () => {
    component.showImportTable = false;
    component.toggleImportTable();
    expect(component.showImportTable).toBeTrue();
  });

  it('should toggle export table and generate export data', () => {
    component.showExportTable = false;
    component.rawMtgCardData = [{ Name: 'Test', Set: 'SET', Number: '001' }];
    spyOn(component, 'generateExportData').and.returnValue('exported');
    component.toggleExportTable();
    expect(component.showExportTable).toBeTrue();
    expect(component.exportedData).toBe('exported');
  });

  it('should generate export data', () => {
    component.rawMtgCardData = [{ Name: 'Test', Set: 'SET', Number: '001' }];
    spyOn(component, 'createOriginalString').and.returnValue('1 Test (SET) 001');
    const result = component.generateExportData();
    expect(result).toContain('Test');
  });

  it('should create original string', () => {
    const card = { Name: 'Test', Set: 'SET', Number: '001' };
    const result = component.createOriginalString(card, 2);
    expect(result).toBe('2 Test (SET) 001');
  });

  it('should get count for card', () => {
    const card = { Name: 'Test' };
    expect(component.getStackCount(card)).toBe(1);
  });

  it('should set card as commander', () => {
    const card = { Name: 'Commander' };
    component.SetCardAsCommander(card);
    expect(component.selectedCommander).toBe(card);
  });

  it('should set card as partner', () => {
    const card = { Name: 'Partner' };
    component.SetCardAsPartner(card);
    expect(component.selectedCommander2).toBe(card);
  });

  it('should check if card is legendary creature', () => {
    const card = { Types: 'Creature', SuperTypes: 'Legendary' };
    expect(component.isLegendaryCreature(card)).toBeTrue();
  });

  it('should check if card can be commander', () => {
    const card = { Types: 'Creature', SuperTypes: 'Legendary', Text: '', Power: 1, Toughness: 1 };
    expect(component.canBeCommander(card)).toBeTrue();
  });

  it('should validate save data', () => {
    expect(component.ValidateSaveData()).toBeTrue();
  });
});
