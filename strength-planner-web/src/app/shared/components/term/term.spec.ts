import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Term } from './term';

@Component({ imports: [Term], template: `<app-term term="rir">RIR</app-term>` })
class Host {}

describe('Term', () => {
  it('stoji zatvoren, a dodir na oznaku otvara objašnjenje', () => {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    const details = (fixture.nativeElement as HTMLElement).querySelector('details')!;
    const summary = details.querySelector('summary')!;

    expect(details.open).toBe(false);
    expect(summary.textContent).toContain('RIR');

    summary.click();

    expect(details.open).toBe(true);
    expect(details.querySelector('p')!.textContent).toContain('broj ponavljanja koja bi još mogao da uradiš');
  });
});
