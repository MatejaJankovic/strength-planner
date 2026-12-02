import { TestBed } from '@angular/core/testing';
import { EmailAddress } from './email-address';

describe('EmailAddress', () => {
  function render(email: string): HTMLElement {
    const fixture = TestBed.createComponent(EmailAddress);
    fixture.componentRef.setInput('email', email);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('offers the line break before the @, and adds no space to the address', () => {
    const element = render('first.last@example.com');
    const afterBreak: string[] = [];
    for (let node = element.querySelector('wbr')!.nextSibling; node; node = node.nextSibling) {
      afterBreak.push(node.textContent ?? '');
    }

    expect(element.textContent).toBe('first.last@example.com');
    expect(afterBreak.join('')).toBe('@example.com');
  });

  it('shows a text without @ whole', () => {
    expect(render('no-at-sign').textContent).toBe('no-at-sign');
  });
});
