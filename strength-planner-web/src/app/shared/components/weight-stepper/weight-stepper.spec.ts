import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  FAST_REPEAT_MS,
  HOLD_DELAY_MS,
  MAX_LOAD_KG,
  REPEATS_BEFORE_FAST,
  REPEAT_MS,
  WeightStepper,
  formatKg,
} from './weight-stepper';

/** Ekran koji vraća težinu u stepper, kao kartica vežbe: bez njega + uvek kreće od iste težine. */
@Component({
  imports: [WeightStepper],
  template: `<app-weight-stepper [value]="value()" [step]="step()" [disabled]="disabled()" (valueChange)="changed($event)" />`,
})
class Host {
  readonly value = signal(0);
  readonly step = signal(2.5);
  readonly disabled = signal(false);
  readonly emitted: number[] = [];
  changed(next: number): void {
    this.emitted.push(next);
    this.value.set(next);
  }
}

describe('WeightStepper', () => {
  function create(value: number, step = 2.5) {
    const fixture = TestBed.createComponent(WeightStepper);
    fixture.componentRef.setInput('value', value);
    fixture.componentRef.setInput('step', step);
    fixture.detectChanges();
    const emitted: number[] = [];
    fixture.componentInstance.valueChange.subscribe((next) => emitted.push(next));
    const plus = fixture.nativeElement.querySelectorAll('button')[1] as HTMLButtonElement;
    return { fixture, emitted, plus };
  }

  // Report G11: the server takes at most 1000 kg, so the screen must not build a set it would refuse.
  it('stops at the largest load the server accepts', () => {
    const { fixture, emitted, plus } = create(MAX_LOAD_KG);

    expect(plus.disabled).toBe(true);
    fixture.componentInstance.increase();
    expect(emitted).toEqual([]);
  });

  it('still steps up to the limit itself', () => {
    const { fixture, emitted, plus } = create(MAX_LOAD_KG - 2.5);

    expect(plus.disabled).toBe(false);
    fixture.componentInstance.increase();
    expect(emitted).toEqual([MAX_LOAD_KG]);
  });

  describe('kucanje težine', () => {
    function host(value: number) {
      const fixture = TestBed.createComponent(Host);
      fixture.componentInstance.value.set(value);
      fixture.detectChanges();
      const root = fixture.nativeElement as HTMLElement;
      const field = root.querySelector('input') as HTMLInputElement;
      const type = (text: string) => {
        field.value = text;
        field.dispatchEvent(new Event('change'));
        fixture.detectChanges();
      };
      return { fixture, root, field, type, host: fixture.componentInstance };
    }

    it('prikazuje težinu sa zarezom i bar jednom decimalom', () => {
      expect(formatKg(80)).toBe('80,0');
      expect(formatKg(77.5)).toBe('77,5');
      expect(formatKg(81.25)).toBe('81,25');
      expect(host(80).field.value).toBe('80,0');
    });

    // Izveštaj: do 80 kg od nule je trebalo 32 dodira, a 81 kg uz korak od 2,5 kg nije moglo da se unese.
    it('otkucana težina van koraka se prihvata, a napomena kaže kuda vode + i −', () => {
      const { type, host: screen, root } = host(80);

      type('81');

      expect(screen.emitted).toEqual([81]);
      expect(root.querySelector('.weight-stepper__note')?.textContent?.trim()).toBe(
        'Van koraka od 2,5 kg: „−“ vodi na 80,0, „+“ na 82,5 kg.',
      );
    });

    it('zarez i tačka su ista decimala', () => {
      const { type, host: screen } = host(80);

      type('77,5');
      type('102.5');

      expect(screen.emitted).toEqual([77.5, 102.5]);
    });

    it('prazno ili nečitljivo polje zadržava težinu i vraća je u polje', () => {
      const { type, host: screen, field } = host(80);

      type('');
      expect(field.value).toBe('80,0');
      type('osamdeset');
      expect(field.value).toBe('80,0');
      expect(screen.emitted).toEqual([]);
    });

    it('granica i dve decimale se vraćaju i u polje', () => {
      const { type, host: screen, field } = host(80);

      type('1200');
      expect(field.value).toBe('1000,0');
      type('80,567');
      expect(field.value).toBe('80,57');
      type('-5');
      expect(field.value).toBe('0,0');
      expect(screen.emitted).toEqual([1000, 80.57, 0]);
    });

    /** Pregled: na telefonu potvrda polja i dodir na + stižu u istom zadatku, pre osvežavanja ekrana. */
    it('dodir na + odmah posle kucanja ide od otkucane težine', () => {
      const { field, fixture, host: screen } = host(60);
      const plus = (fixture.nativeElement as HTMLElement).querySelectorAll('button')[1] as HTMLButtonElement;

      field.value = '80';
      field.dispatchEvent(new Event('change'));
      plus.click();
      fixture.detectChanges();

      expect(screen.emitted).toEqual([80, 82.5]);
      expect(field.value).toBe('82,5');
    });

    /**
     * Provera ispravki u #181: poslata težina je ostajala zapamćena i posle nego što ju je ekran preuzeo, pa
     * se vraćala kad ekran opet postavi težinu od koje je krenula (izmena serije na 60 kg posle + na 62,5).
     */
    it('kad ekran vrati raniju težinu, + i kucanje idu od nje', () => {
      const { field, fixture, host: screen, type } = host(60);
      const [minus, plus] = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button'));

      plus.click();
      fixture.detectChanges();
      screen.value.set(60);
      fixture.detectChanges();
      expect(field.value).toBe('60,0');

      plus.click();
      fixture.detectChanges();
      expect(screen.value()).toBe(62.5);

      screen.value.set(60);
      fixture.detectChanges();
      minus.click();
      fixture.detectChanges();
      expect(screen.value()).toBe(57.5);

      screen.value.set(60);
      fixture.detectChanges();
      type('62,5');
      expect(screen.value()).toBe(62.5);
    });

    it('ugašen unos ne menja ono što čitač ekrana čuje', () => {
      const { fixture, root, host: screen } = host(81);
      const live = () => root.querySelector('[aria-live="polite"]')?.textContent?.trim();
      const before = live();

      // Završen trening gasi unos na svim karticama odjednom; nijedna ne treba da se javi.
      screen.disabled.set(true);
      fixture.detectChanges();

      expect(before).toContain('Van koraka');
      expect(live()).toBe(before);
      expect(root.querySelector('.weight-stepper__note')).toBeNull();
    });

    it('korak sa nulom posle zareza se piše tačno', () => {
      const { fixture, host: screen, root } = host(81);
      screen.step.set(1.05);
      fixture.detectChanges();

      expect(root.querySelector('.weight-stepper__note')?.textContent).toContain('Van koraka od 1,05 kg');
    });

    it('nova težina i napomena se javljaju čitaču ekrana, a napomena je vezana za polje', () => {
      const { type, root, field } = host(80);

      type('81');

      expect(root.querySelector('[aria-live="polite"]')?.textContent?.trim()).toBe(
        '81,0 kg. Van koraka od 2,5 kg: „−“ vodi na 80,0, „+“ na 82,5 kg.',
      );
      const note = root.querySelector('.weight-stepper__note') as HTMLElement;
      expect(field.getAttribute('aria-describedby')).toBe(note.id);

      type('82,5');
      expect(field.hasAttribute('aria-describedby')).toBe(false);
    });

    it('napomena o koraku ne postoji dok je težina na koraku', () => {
      expect(host(82.5).root.querySelector('.weight-stepper__note')).toBeNull();
    });
  });

  describe('dugo držanje + i −', () => {
    beforeEach(() => vi.useFakeTimers());
    afterEach(() => vi.useRealTimers());

    function hold(value: number) {
      const fixture = TestBed.createComponent(Host);
      fixture.componentInstance.value.set(value);
      fixture.detectChanges();
      const [minus, plus] = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button'));
      const press = (button: HTMLButtonElement) => button.dispatchEvent(new MouseEvent('pointerdown', { button: 0 }));
      const release = (button: HTMLButtonElement) => {
        button.dispatchEvent(new MouseEvent('pointerup', { button: 0 }));
        // Pregledač posle puštanja šalje i klik.
        button.click();
      };
      const wait = (ms: number) => {
        vi.advanceTimersByTime(ms);
        fixture.detectChanges();
      };
      return { fixture, minus, plus, press, release, wait, host: fixture.componentInstance };
    }

    it('kratak dodir je jedan korak', () => {
      const { plus, press, release, wait, host: screen } = hold(80);

      press(plus);
      wait(HOLD_DELAY_MS - 50);
      release(plus);

      expect(screen.emitted).toEqual([82.5]);
    });

    it('držanje ponavlja korak, ubrzava, i klik posle puštanja ne dodaje još jedan', () => {
      const { plus, press, release, wait, host: screen } = hold(0);

      press(plus);
      wait(HOLD_DELAY_MS);
      for (let index = 1; index < REPEATS_BEFORE_FAST; index++) {
        wait(REPEAT_MS);
      }
      expect(screen.emitted.length).toBe(REPEATS_BEFORE_FAST);

      // Sledeći koraci idu brže: 24 do 80 kg za nešto više od sekunde.
      for (let index = 0; index < 24; index++) {
        wait(FAST_REPEAT_MS);
      }
      release(plus);
      wait(1000);

      expect(screen.value()).toBe(80);
      expect(screen.emitted.length).toBe(32);
    });

    /** Pregled: držanje koje se završi bez klika (dugme ugašeno na granici) je gutalo sledeći pritisak tastera. */
    it('posle držanja do granice sledeći klik sa tastature radi', () => {
      const { minus, plus, press, release, wait, host: screen } = hold(5);

      press(minus);
      wait(HOLD_DELAY_MS);
      wait(REPEAT_MS);
      minus.dispatchEvent(new MouseEvent('pointerup', { button: 0 }));
      expect(screen.value()).toBe(0);
      expect(minus.disabled).toBe(true);

      wait(1000);
      plus.click();
      wait(0);

      expect(screen.value()).toBe(2.5);
      void release;
    });

    it('držanje − staje na nuli', () => {
      const { minus, press, release, wait, host: screen } = hold(5);

      press(minus);
      wait(HOLD_DELAY_MS);
      for (let index = 0; index < 10; index++) {
        wait(REPEAT_MS);
      }
      release(minus);

      expect(screen.value()).toBe(0);
      expect(screen.emitted).toEqual([2.5, 0]);
    });
  });
});
