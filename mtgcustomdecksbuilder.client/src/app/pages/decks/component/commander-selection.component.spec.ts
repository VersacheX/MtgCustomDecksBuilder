import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpClientTestingModule } from '@angular/common/http/testing';
import { CommanderSelectionComponent } from './commander-selection.component';

describe('CommanderSelectionComponent', () => {
  let component: CommanderSelectionComponent;
  let fixture: ComponentFixture<CommanderSelectionComponent>;

  const commandersMock = [
    { Name: 'A', Text: 'Partner', Keywords: ['Partner'], Power: '2', Toughness: '2' },
    { Name: 'B', Text: 'Partner with A', Keywords: ['Partner with'], Power: '2', Toughness: '2' },
    { Name: 'C', Text: 'Partner', Keywords: ['Partner'], Power: '2', Toughness: '2' },
    { Name: 'D', Text: '', Keywords: [], Power: '2', Toughness: '2' }
  ];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      declarations: [CommanderSelectionComponent],
      imports: [HttpClientTestingModule],
      providers: [{ provide: 'BASE_URL', useValue: 'http://localhost/' }]
    });

    TestBed.overrideComponent(CommanderSelectionComponent, {
      set: { template: '' }
    });

    await TestBed.compileComponents();

    fixture = TestBed.createComponent(CommanderSelectionComponent);
    component = fixture.componentInstance;
    component.commanders = commandersMock;
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should emit commanderSelected when onCommanderChange is called', () => {
    spyOn(component.commanderSelected, 'emit');
    component.selectedPartner = commandersMock[3];
    component.onCommanderChange(commandersMock[0]);
    expect(component.commanderSelected.emit).toHaveBeenCalledWith(commandersMock[0]);
    expect(component.selectedCommander).toBe(commandersMock[0]);
    expect(component.selectedPartner).toBeNull();
  });

  it('should emit partnerSelected when onPartnerChange is called', () => {
    spyOn(component.partnerSelected, 'emit');
    component.onPartnerChange(commandersMock[2]);
    expect(component.partnerSelected.emit).toHaveBeenCalledWith(commandersMock[2]);
    expect(component.selectedPartner).toBe(commandersMock[2]);
  });

  it('should find exclusive partner', () => {
    component.selectedCommander = commandersMock[0]; // A
    const partner = component.findExclusivePartner();
    expect(partner).toBe(commandersMock[1]); // B
  });

  it('should get generic partners', () => {
    component.selectedCommander = commandersMock[0]; // A
    const partners = component.getGenericPartners();
    expect(partners).toContain(commandersMock[2]); // C
    expect(partners).not.toContain(commandersMock[0]); // not itself
    expect(partners).not.toContain(commandersMock[1]); // not "Partner with"
  });

  it('should get partner options (exclusive)', () => {
    component.selectedCommander = commandersMock[0]; // A
    const options = component.getPartnerOptions();
    expect(options.length).toBe(1);
    expect(options[0]).toBe(commandersMock[1]);
  });

  it('should get partner options (generic)', () => {
    component.selectedCommander = commandersMock[2]; // C
    const options = component.getPartnerOptions();
    expect(options).toContain(commandersMock[0]);
    expect(options).not.toContain(commandersMock[2]);
  });
});
