import { Directive, ElementRef, HostListener, OnDestroy, Renderer2 } from '@angular/core';

@Directive({
  selector: '[cardImageHoverPopup]'
})
export class CardImageHoverPopupDirective implements OnDestroy {
  private popup: HTMLElement;

  constructor(private el: ElementRef, private renderer: Renderer2) { }

  @HostListener('mouseenter') onMouseEnter() {
    this.createPopup();
  }

  @HostListener('mousemove', ['$event']) onMouseMove(event: MouseEvent) {
    this.positionPopup(event);
  }

  @HostListener('mouseleave') onMouseLeave() {
    this.destroyPopup();
  }

  ngOnDestroy() {
    this.destroyPopup();
  }

  //private createPopup() {
  //  const card = this.el.nativeElement.getAttribute('data-card');
  //  const cardJson = JSON.parse(card)

  //  let imageUrl = cardJson.ImageUrl;

  //  if (!imageUrl && Array.isArray(cardJson.ScryfallCardFaces) && cardJson.ScryfallCardFaces.length > 0) {
  //    const firstFace = cardJson.ScryfallCardFaces[0];
  //    if (firstFace.Image_Uris && firstFace.Image_Uris.Normal) {
  //      imageUrl = firstFace.Image_Uris.Normal;
  //    }
  //  }

  //  this.popup = this.renderer.createElement('img');
  //  this.renderer.setStyle(this.popup, 'position', 'absolute');
  //  this.renderer.setStyle(this.popup, 'height', '500px');
  //  this.renderer.setStyle(this.popup, 'pointer-events', 'none');
  //  this.renderer.setStyle(this.popup, 'z-index', '9999');
  //  this.renderer.setAttribute(this.popup, 'src', imageUrl);

  //  this.renderer.appendChild(document.body, this.popup);
  //}

  private createPopup() {
    const card = this.el.nativeElement.getAttribute('data-card');
    let height = this.el.nativeElement.getAttribute('data-height');
    const cardJson = JSON.parse(card);

    let imageUrl = cardJson.ImageUrl;

    if (!imageUrl && Array.isArray(cardJson.ScryfallCardFaces) && cardJson.ScryfallCardFaces.length > 0) {
      const firstFace = cardJson.ScryfallCardFaces[0];
      if (firstFace.Image_Uris && firstFace.Image_Uris.Normal) {
        imageUrl = firstFace.Image_Uris.Normal;
      }
    }

    if (height == null)
      height = 500;

    this.popup = this.renderer.createElement('img');
    this.renderer.setStyle(this.popup, 'position', 'absolute');
    this.renderer.setStyle(this.popup, 'height', height + 'px');
    this.renderer.setStyle(this.popup, 'pointer-events', 'none');
    this.renderer.setStyle(this.popup, 'z-index', '9999');
    this.renderer.setAttribute(this.popup, 'src', imageUrl);

    this.renderer.appendChild(document.body, this.popup);
  }

  private positionPopup(event: MouseEvent) {
    const scrollY = window.scrollY || window.pageYOffset;
    const scrollX = window.scrollX || window.pageXOffset;
    const popupHeight = this.popup.offsetHeight;
    const popupWidth = this.popup.offsetWidth;

    // Read offsets as percentages, default to 0
    const hoffsetAttr = this.el.nativeElement.getAttribute('data-hoffset');
    const voffsetAttr = this.el.nativeElement.getAttribute('data-voffset');
    const hoffsetPercent = hoffsetAttr !== null ? Number(hoffsetAttr) : 0;
    const voffsetPercent = voffsetAttr !== null ? Number(voffsetAttr) : 0;

    // Calculate pixel offsets
    const hoffset = popupWidth * hoffsetPercent;
    const voffset = popupHeight * voffsetPercent;

    let left = (event.clientX + scrollX - popupWidth / 2) + hoffset;
    let top = (event.clientY + scrollY - popupHeight / 2) + voffset;

    // Prevent overflow right
    if (left + popupWidth > window.innerWidth + scrollX) {
      // Move image to the left of the cursor, using the same offset
      left = (event.clientX + scrollX - popupWidth / 2) - hoffset;
      // If still overflows, clamp to right edge
      if (left < scrollX) {
        left = window.innerWidth + scrollX - popupWidth - 10;
      }
    }

    // Prevent overflow left
    if (left < scrollX) {
      left = scrollX + 10;
    }

    // Prevent overflow bottom
    if (top + popupHeight > window.innerHeight + scrollY) {
      // Move image above the cursor, using the same offset
      top = (event.clientY + scrollY - popupHeight / 2) - voffset;
      // If still overflows, clamp to bottom edge
      if (top < scrollY) {
        top = window.innerHeight + scrollY - popupHeight - 10;
      }
    }

    // Prevent overflow top
    if (top < scrollY) {
      top = scrollY + 10;
    }

    this.renderer.setStyle(this.popup, 'top', `${top}px`);
    this.renderer.setStyle(this.popup, 'left', `${left}px`);
  }

  //private positionPopup(event: MouseEvent) {
  //  const scrollY = window.scrollY || window.pageYOffset;
  //  const scrollX = window.scrollX || window.pageXOffset;
  //  const popupHeight = this.popup.offsetHeight;
  //  const popupWidth = this.popup.offsetWidth;
  //  this.renderer.setStyle(this.popup, 'top', `${event.clientY + scrollY - popupHeight / 2}px`);
  //  this.renderer.setStyle(this.popup, 'left', `${event.clientX + scrollX - popupWidth / 2}px`);
  //}

  private destroyPopup() {
    if (this.popup) {
      this.renderer.removeChild(document.body, this.popup);
      this.popup = null;
    }
  }
}
