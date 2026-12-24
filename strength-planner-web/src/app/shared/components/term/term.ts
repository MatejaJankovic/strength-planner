import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

/** Objašnjenja stručnih oznaka, na jednom mestu: ista oznaka svuda znači isto. */
const EXPLANATIONS = {
  rir: 'RIR je broj ponavljanja koja bi još mogao da uradiš pre otkaza. RIR 2 znači da si stao dva ponavljanja ranije.',
  e1rm:
    'e1RM je procena koliko bi podigao za jedno ponavljanje, izračunata iz tvoje najbolje serije. Kod vežbi sa ' +
    'sopstvenom masom uračunata je i ona.',
  tm: 'TM je telesna masa koju vežba nosi; uz nju piše dodata težina.',
  deload:
    'Deload je lakša nedelja: oko pola serija, obično oko 90% težine i više rezerve, da se umor skine pre nego što nastaviš.',
  fatigue:
    'Ocena umora se računa kad završiš nedelju, iz rezerve, otkaza, snage, volumena i tvog odgovora posle treninga. ' +
    'Što je veća, umor je veći. Na srednjem i naprednom nivou visoka ocena povlači lakšu nedelju ranije, najviše jednom u bloku.',
} as const;

export type TermKey = keyof typeof EXPLANATIONS;

/**
 * Oznaka koja na dodir kaže šta znači. `details` sam radi i sa tastaturom i sa čitačem ekrana, i ne zauzima mesto dok
 * je zatvoren: vežbač koji zna šta je RIR vidi samo ikonicu.
 */
@Component({
  selector: 'app-term',
  imports: [MatIconModule],
  template: `
    <details>
      <summary><ng-content /><mat-icon aria-hidden="true">info_outline</mat-icon></summary>
      <p>{{ explanation() }}</p>
    </details>
  `,
  styleUrl: './term.scss',
})
export class Term {
  readonly term = input.required<TermKey>();
  protected readonly explanation = computed(() => EXPLANATIONS[this.term()]);
}
