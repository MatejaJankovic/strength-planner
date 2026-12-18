import { ComponentFixture } from '@angular/core/testing';

/**
 * Pomoć testovima ekrana treninga: kartica je skupljena dok se ne dodirne, a beleška, zamena i uklanjanje
 * su u meniju sa tri tačke, koji se crta van kartice (u sloju iznad strane). Testovi idu istim putem kao
 * lifter: dodir na naziv, pa na tri tačke, pa na stavku.
 */

function root(fixture: ComponentFixture<unknown>): HTMLElement {
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

function clean(text: string | null): string {
  return (text ?? '').replace(/\s+/g, ' ').trim();
}

/** Otvara karticu po redu (od nule) ako je skupljena, i vraća je. */
export function expandCard(fixture: ComponentFixture<unknown>, index: number): HTMLElement {
  const card = root(fixture).querySelectorAll<HTMLElement>('app-exercise-card')[index];
  if (!card) {
    throw new Error(`Nema kartice ${index}`);
  }

  const toggle = card.querySelector<HTMLButtonElement>('.card__toggle')!;
  if (toggle.getAttribute('aria-expanded') !== 'true') {
    toggle.click();
    fixture.detectChanges();
  }
  return card;
}

function openMenu(fixture: ComponentFixture<unknown>, index: number): { trigger: HTMLButtonElement; items: HTMLButtonElement[] } {
  const trigger = expandCard(fixture, index).querySelector<HTMLButtonElement>('.card__more')!;
  trigger.click();
  fixture.detectChanges();
  const panels = document.querySelectorAll('.mat-mdc-menu-panel');
  const panel = panels[panels.length - 1];
  return { trigger, items: Array.from(panel?.querySelectorAll<HTMLButtonElement>('.mat-mdc-menu-item') ?? []) };
}

/** Stavke menija sa tri tačke na kartici; meni se posle zatvara. */
export function menuLabels(fixture: ComponentFixture<unknown>, index: number): string[] {
  const { trigger, items } = openMenu(fixture, index);
  const labels = items.map((item) => clean(item.textContent));
  trigger.click();
  fixture.detectChanges();
  return labels;
}

/** Bira stavku menija sa tri tačke na kartici. */
export function chooseFromMenu(fixture: ComponentFixture<unknown>, index: number, label: string): void {
  const { items } = openMenu(fixture, index);
  const item = items.find((candidate) => clean(candidate.textContent).includes(label));
  if (!item) {
    throw new Error(`Nema stavke „${label}" u meniju kartice ${index}`);
  }
  item.click();
  fixture.detectChanges();
}
