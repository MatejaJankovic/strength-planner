import { Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { commitNumber } from '../../number-field';

let nextId = 0;

// Tolerancija za poređenje sa mrežom koraka (npr. 82.5 / 2.5 ne sme da promaši zbog float-a).
const GRID_EPSILON = 1e-9;

/** Najveće opterećenje koje server prima (`TrainingConstants.MaxLoadKg`); serija preko njega bi bila odbijena. */
export const MAX_LOAD_KG = 1000;

/** Koliko dugo se drži + ili − pre nego što korak počne da se ponavlja, i koliko brzo se ponavlja. */
export const HOLD_DELAY_MS = 450;
export const REPEAT_MS = 110;
export const FAST_REPEAT_MS = 45;
/** Posle ovoliko ponavljanja korak ide brže: od 0 do 80 kg je 32 koraka od 2,5 kg. */
export const REPEATS_BEFORE_FAST = 8;
/** Klik koji stigne ovoliko posle puštanja dugog držanja je deo tog držanja, ne nov dodir. */
export const CLICK_AFTER_HOLD_MS = 400;

/**
 * Težina u kilogramima kako je lifter čita i kuca: decimalni zarez, bar jedna decimala (80,0 i 77,5,
 * kao što je stepper ranije pisao 80.0 i 77.5), najviše dve. Tekst se čita nazad iz polja, pa nema tačku za hiljade (za prikaz je `formatKg` iz `shared/decimal`).
 */
export function fieldKg(value: number): string {
  const rounded = Math.round(value * 100) / 100;
  const text = Number.isInteger(rounded) ? rounded.toFixed(1) : String(rounded);
  return text.replace('.', ',');
}

/**
 * Težina serije: polje u koje se kuca, i + i − koji idu po koraku opterećenja.
 *
 * Izveštaj o testiranju: težina je bila samo prikaz sa dugmadima, pa je do 80 kg od nule trebalo 32
 * dodira, a težina van koraka (81 kg uz korak od 2,5 kg) nije mogla ni da se unese. Sada se broj kuca
 * (zarez ili tačka), a dugo držanje + ili − ponavlja korak i ubrzava.
 */
@Component({
  selector: 'app-weight-stepper',
  templateUrl: './weight-stepper.html',
  styleUrl: './weight-stepper.scss',
})
export class WeightStepper {
  readonly value = input(0);
  readonly step = input(2.5);
  readonly min = input(0);
  readonly max = input(MAX_LOAD_KG);
  readonly label = input('Ciljno opterećenje');
  readonly disabled = input(false);
  readonly valueChange = output<number>();

  /** Jedinstven id napomene o koraku, za `aria-describedby` polja. */
  protected readonly noteId = `weight-step-note-${nextId++}`;

  readonly canDecrease = computed(() => !this.disabled() && this.snapped(-1) >= this.min());
  readonly canIncrease = computed(() => !this.disabled() && this.snapped(1) <= this.max());

  /** Korak u tekstu dugmadi, bez veštačkog zaokruživanja (1.25 je „1,25“). */
  readonly stepLabel = computed(() => String(this.step()).replace('.', ','));

  /**
   * Poslednja težina koju je steper sam poslao, dok je ekran ne vrati kroz `value`. Na telefonu dodir
   * na + posle kucanja stiže u istom zadatku kao i potvrda polja, pre nego što ekran osveži `value`, pa
   * bi korak krenuo od stare težine i progutao otkucanu (pregled: 60, otkucano 80, + je davalo 62,5).
   */
  private readonly sent = signal<{ input: number; value: number } | null>(null);

  /** Težina od koje se računa sledeći korak: poslata, dok je ekran ne preuzme, inače ona iz ekrana. */
  private readonly current = computed(() => {
    const sent = this.sent();
    return sent !== null && sent.input === this.value() ? sent.value : this.value();
  });

  readonly display = computed(() => fieldKg(this.value()));

  /**
   * Šta čitač ekrana kaže posle + ili −: polje za kucanje to samo ne javlja, a `<output>` jeste. Ne zavisi
   * od toga da li je unos ugašen, da se kartice ne bi javljale same kad trening počne ili se završi.
   */
  readonly announcement = computed(() => {
    const note = this.offStepText();
    return `${fieldKg(this.value())} kg${note ? `. ${note}` : ''}`;
  });

  /** Dugačak broj („1000,0“, „102,25“) ide manjim slovima, da stane i na ekran od 320 px. */
  readonly isLong = computed(() => this.display().length >= 6);

  /**
   * Težina koja nije na koraku (81 kg uz korak od 2,5 kg) se prihvata: tako je možda stvarno podignuta.
   * Napomena kaže kuda vode + i −, jer oni idu po koraku.
   */
  readonly offStepNote = computed(() => (this.disabled() ? null : this.offStepText()));

  private readonly offStepText = computed(() => {
    const value = this.value();
    const step = this.step();
    if (step <= 0 || Math.abs(value / step - Math.round(value / step)) < 1e-6) {
      return null;
    }

    return `Van koraka od ${this.stepLabel()} kg: „−“ vodi na ${fieldKg(this.snapped(-1))}, „+“ na ${fieldKg(this.snapped(1))} kg.`;
  });

  private holdTimer: ReturnType<typeof setTimeout> | null = null;
  private repeats = 0;
  /** Držanje je pomerilo težinu; klik koji pregledač pošalje posle puštanja ne sme da doda još jedan korak. */
  private heldAndStepped = false;
  /** Do kada je klik deo upravo završenog držanja. Rok, a ne zastavica: klik posle držanja ne stiže uvek. */
  private swallowClickUntil = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopHold());

    // Čim ekran pošalje novu težinu, ona važi, a poslata se zaboravlja. Inače bi se vratila kad ekran
    // kasnije postavi istu težinu od koje je krenula (izmena serije, zamena, početak treninga), pa bi +
    // išao od težine koju polje ne pokazuje (provera ispravki u #181).
    effect(() => {
      const value = this.value();
      untracked(() => {
        const sent = this.sent();
        if (sent !== null && value !== sent.input) {
          this.sent.set(null);
        }
      });
    });
  }

  decrease(): void {
    if (!this.canDecrease()) {
      return;
    }

    this.send(this.snapped(-1));
  }

  increase(): void {
    if (!this.canIncrease()) {
      return;
    }

    this.send(this.snapped(1));
  }

  /**
   * Otkucana težina, kad se polje potvrdi. Prazno ili nečitljivo polje zadržava staru težinu; zarez je
   * decimalna tačka; granice 0 i 1000 kg i dve decimale (koliko čuva baza) se vraćaju i u polje.
   */
  commit(raw: string, field?: HTMLInputElement): void {
    const value = commitNumber(
      raw,
      this.current(),
      (typed) => clamp(Math.round(typed * 100) / 100, this.min(), this.max()),
      field,
      fieldKg,
    );

    if (value !== this.current()) {
      this.send(value);
    }
  }

  protected click(direction: 1 | -1): void {
    if (Date.now() < this.swallowClickUntil) {
      this.swallowClickUntil = 0;
      return;
    }

    if (direction === 1) {
      this.increase();
    } else {
      this.decrease();
    }
  }

  /** Dugo držanje: posle kratke pauze korak se ponavlja, a posle nekoliko koraka ide brže. */
  protected startHold(direction: 1 | -1, event: PointerEvent): void {
    if (event.button !== 0) {
      return;
    }

    this.stopHold();
    this.heldAndStepped = false;
    this.swallowClickUntil = 0;
    this.repeats = 0;
    this.holdTimer = setTimeout(() => this.repeat(direction), HOLD_DELAY_MS);
  }

  protected stopHold(): void {
    if (this.holdTimer !== null) {
      clearTimeout(this.holdTimer);
      this.holdTimer = null;
    }

    if (this.heldAndStepped) {
      this.heldAndStepped = false;
      this.swallowClickUntil = Date.now() + CLICK_AFTER_HOLD_MS;
    }
  }

  private repeat(direction: 1 | -1): void {
    const canStep = direction === 1 ? this.canIncrease() : this.canDecrease();
    if (!canStep) {
      this.holdTimer = null;
      return;
    }

    this.heldAndStepped = true;
    if (direction === 1) {
      this.increase();
    } else {
      this.decrease();
    }

    this.repeats += 1;
    const delay = this.repeats >= REPEATS_BEFORE_FAST ? FAST_REPEAT_MS : REPEAT_MS;
    this.holdTimer = setTimeout(() => this.repeat(direction), delay);
  }

  private send(value: number): void {
    this.sent.set({ input: this.value(), value });
    this.valueChange.emit(value);
  }

  /**
   * Sledeća vrednost na mreži koraka u traženom smeru. Zaokruživanje na najbližu
   * vrednost ovde ne valja: kada tekuća težina nije na mreži (npr. 82.5 kg uz korak
   * od 5 kg, posle promene koraka), "+" bi skočio 7.5 kg a "−" pao samo 2.5 kg.
   */
  private snapped(direction: 1 | -1): number {
    const step = this.step();
    const grid = this.current() / step;
    const next =
      direction === 1
        ? Math.floor(grid + GRID_EPSILON) + 1
        : Math.ceil(grid - GRID_EPSILON) - 1;

    // toFixed skida float drift kod koraka koji nisu stepen dvojke (npr. 2.33).
    return Number((next * step).toFixed(2));
  }
}

function clamp(value: number, min: number, max: number): number {
  return Math.min(Math.max(value, min), max);
}
