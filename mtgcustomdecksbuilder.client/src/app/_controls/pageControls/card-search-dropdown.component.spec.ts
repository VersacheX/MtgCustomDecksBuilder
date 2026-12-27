import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { CardSearchDropdownComponent } from './card-search-dropdown.component';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { ElementRef } from '@angular/core';
import { of } from 'rxjs';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { BrowserAnimationsModule } from '@angular/platform-browser/animations';

describe('CardSearchDropdownComponent', () => {
  let component: CardSearchDropdownComponent;
  let fixture: ComponentFixture<CardSearchDropdownComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      declarations: [CardSearchDropdownComponent],
      imports: [HttpClientTestingModule, FormsModule, ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatSelectModule, BrowserAnimationsModule],
      providers: [
        { provide: 'BASE_URL', useValue: 'http://localhost/' }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(CardSearchDropdownComponent);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);

    component.ColorIdentity = 'W,U';
    component.Homebrew = { id: 1 };
    component.DeckList = [{ Name: 'TestCard' }];
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should set searchControl value and clear cards on empty input in onSearch', () => {
    component.cards = [{ Name: 'TestCard' }];
    const event = { target: { value: '' } } as any;
    component.onSearch(event);
    expect(component.searchControl.value).toBe('');
    expect(component.cards.length).toBe(0);
  });

  it('should set searchControl value on non-empty input in onSearch', () => {
    const event = { target: { value: 'Test' } } as any;
    component.onSearch(event);
    expect(component.searchControl.value).toBe('Test');
  });

  it('should call http.post in searchCards', () => {
    const query = 'Test';
    component.Homebrew = { id: 1 };
    component.DeckList = [{ Name: 'TestCard' }];
    component.ColorIdentity = 'W,U';
    component['baseUrl'] = 'http://localhost/';
    component.searchCards(query).subscribe();
    const req = httpMock.expectOne('http://localhost/mtgcard/GetDropdownSuggestions');
    expect(req.request.method).toBe('POST');
    expect(req.request.body.Query).toBe(query);
    req.flush([]);
  });

  it('should emit cardSelected and clear input/cards on onCardSelected', () => {
    spyOn(component.cardSelected, 'emit');
    component.searchControl.setValue('Test');
    component.cards = [{ Name: 'TestCard' }];
    const card = { Name: 'SelectedCard' };
    component.onCardSelected(card);
    expect(component.cardSelected.emit).toHaveBeenCalledWith(card);
    expect(component.searchControl.value).toBe('');
    expect(component.cards.length).toBe(0);
  });

  it('should subscribe to searchControl valueChanges in ngOnInit', fakeAsync(() => {
    spyOn(component, 'searchCards').and.returnValue(of([{ Name: 'TestCard' }]));
    component.ngOnInit();
    component.searchControl.setValue('Test');
    tick(751); // Wait for debounceTime to pass
    expect(component.cards.length).toBe(1);
    expect(component.cards[0].Name).toBe('TestCard');
  }));

  // Uncomment and adjust if you want to test adjustListWidth
  // it('should adjust list width in adjustListWidth', () => {
  //   component.cards = [{ Name: 'LongCardName' }, { Name: 'Short' }];
  //   component.cardList = { nativeElement: { style: { width: '' } } } as ElementRef;
  //   component['adjustListWidth']();
  //   expect(component.cardList.nativeElement.style.width).toBe('12ch');
  // });
});
