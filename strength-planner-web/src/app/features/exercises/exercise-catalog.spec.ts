import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ExerciseCatalog } from './exercise-catalog';

/**
 * Katalog vežbi je nastao spajanjem dve kartice sa ekrana profila — spiska sopstvenih
 * vežbi i koraka opterećenja. Ni jedna ni druga nisu imale testove; test za korak je
 * najvažniji, jer taj kod ručno prepisuje vrednost u `<select>`:
 *
 * Angular ne prepisuje `[selected]` kada se model nije promenio, pa odbijena izmena ostaje
 * u prikazu i select laže o stanju servera. Ista greška je u ovoj sesiji potvrđena i
 * popravljena u `MeasureInput`, gde se videla samo na ekranu.
 */
describe('ExerciseCatalog', () => {
  let fixture: ComponentFixture<ExerciseCatalog>;
  let http: HttpTestingController;

  const BACK_SQUAT = {
    id: 'e1',
    name: 'Back Squat',
    type: 'Compound',
    equipment: 'Barbell',
    isCustom: false,
    weightStepKg: 2.5,
    defaultWeightStepKg: 2.5,
    isWeightStepOverridden: false,
    muscles: [{ muscleGroup: 'Quads', contribution: 1 }],
  };

  const BENCH = { ...BACK_SQUAT, id: 'e2', name: 'Bench Press' };
  const OWN = { ...BACK_SQUAT, id: 'e3', name: 'Hack Squat', isCustom: true };

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'profile', children: [] }]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function load(exercises: unknown[] = [BACK_SQUAT, BENCH, OWN]): void {
    fixture = TestBed.createComponent(ExerciseCatalog);

    http.expectOne((request) => request.url.endsWith('/exercises/muscle-groups')).flush([
      'Quads',
      'Glutes',
    ]);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush(exercises);

    fixture.detectChanges();
  }

  function component(): any {
    return fixture.componentInstance as any;
  }

  function stepSelect(index = 0): HTMLSelectElement {
    return fixture.nativeElement.querySelectorAll('.step-controls select')[index];
  }

  it('prikazuje jedan red po vežbi, sa selektom za korak', () => {
    load();

    expect(fixture.nativeElement.querySelectorAll('.exlist__item').length).toBe(3);
    expect(fixture.nativeElement.querySelectorAll('.step-controls select').length).toBe(3);
  });

  it('sopstvena vežba nosi bedž, sistemska ne', () => {
    load();

    const rows: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('.exlist__item'));
    const badges = rows.map((row) =>
      Array.from(row.querySelectorAll('.badge')).map((badge) => badge.textContent!.trim()),
    );

    expect(badges).toEqual([[], [], ['tvoja']]);
  });

  it('broji ukupno i sopstvene vežbe', () => {
    load();

    expect(component().totalCount()).toBe(3);
    expect(component().customCount()).toBe(1);
  });

  it('pretraga filtrira spisak, i prazan unos ga vraća', () => {
    load();

    component().setFilter('squat');
    fixture.detectChanges();
    expect(component().filteredExercises().map((e: any) => e.name)).toEqual([
      'Back Squat',
      'Hack Squat',
    ]);

    component().setFilter('');
    fixture.detectChanges();
    expect(component().filteredExercises().length).toBe(3);
  });

  it('pretraga ne razlikuje velika i mala slova', () => {
    load();

    component().setFilter('BENCH');

    expect(component().filteredExercises().map((e: any) => e.name)).toEqual(['Bench Press']);
  });

  it('oprema i mišići se pišu na srpskom, a serveru se šalju izvorne vrednosti', () => {
    load();
    const text = (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');

    expect(text).toContain('Šipka · Kvadriceps');
    expect(text).toContain('3 vežbe u katalogu, od toga 1 tvoja.');

    component().addOpen.set(true);
    fixture.detectChanges();
    const options = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLOptionElement>('#ex-primary option')].slice(1);
    expect(options.map((option) => [option.value, option.text])).toEqual([
      ['Quads', 'Kvadriceps'],
      ['Glutes', 'Gluteus'],
    ]);
  });

  it('izmena koraka se šalje serveru', () => {
    load();

    const select = stepSelect();
    select.value = '1.25';
    select.dispatchEvent(new Event('change'));

    const request = http.expectOne(
      (candidate) => candidate.url.includes('/weight-step') && candidate.method === 'PUT',
    );
    expect(request.request.body).toEqual({ weightStepKg: 1.25 });

    request.flush({ ...BACK_SQUAT, weightStepKg: 1.25, isWeightStepOverridden: true });
    fixture.detectChanges();

    expect(component().weightStepSaved()).toBe('Korak za „Back Squat“ je sada 1,25 kg.');
    expect(fixture.nativeElement.textContent).toContain('Vrati 2,5 kg');
  });

  it('izbor iste vrednosti ne šalje zahtev', () => {
    // Bez ove provere bi svaki `change` bez izmene trošio poziv ka serveru.
    load();

    const select = stepSelect();
    select.value = '2.5';
    select.dispatchEvent(new Event('change'));

    // Nema zahteva - `afterEach` sa `http.verify()` bi pao da je nešto poslato.
    expect(component().savingStepId()).toBeNull();
  });

  /**
   * Prijavljena greška iz iste sesije, u drugoj komponenti: Angular ne prepisuje
   * `[selected]` kada se model nije promenio, pa odbijena izmena ostaje u prikazu.
   */
  it('odbijena izmena koraka se ručno vraća u select', () => {
    load();

    const select = stepSelect();
    select.value = '10';
    select.dispatchEvent(new Event('change'));

    http
      .expectOne((candidate) => candidate.url.includes('/weight-step'))
      .flush({ errors: ['Nije dozvoljeno.'] }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    // Model je ostao na 2.5, pa i select mora.
    expect(select.value).toBe('2.5');
    expect(component().weightStepError()).not.toBeNull();
    expect(component().savingStepId()).toBeNull();
  });

  it('server koji zaokruži korak diktira šta select prikazuje', () => {
    load();

    const select = stepSelect();
    select.value = '5';
    select.dispatchEvent(new Event('change'));

    // Server vraća 2.5, ne 5 - prikaz mora da prati njega, a ne izbor korisnika.
    http
      .expectOne((candidate) => candidate.url.includes('/weight-step'))
      .flush({ ...BACK_SQUAT, weightStepKg: 2.5 });
    fixture.detectChanges();

    expect(select.value).toBe('2.5');
  });

  it('vraćanje na podrazumevani korak šalje null', () => {
    load([{ ...BACK_SQUAT, weightStepKg: 5, isWeightStepOverridden: true }, BENCH, OWN]);

    component().resetWeightStep({ ...BACK_SQUAT, weightStepKg: 5 });

    const request = http.expectOne((candidate) => candidate.url.includes('/weight-step'));
    expect(request.request.body).toEqual({ weightStepKg: null });

    request.flush(BACK_SQUAT);
  });

  it('korak koji nije na listi se dodaje u ponude, da select ne padne na prvu', () => {
    // Vrednost postavljena direktno preko API-ja mora da se vidi, a ne da tiho postane 0.5.
    load();

    // Vrednost opcije se čita nazad i ostaje sa tačkom; zarez je samo u tekstu.
    expect([...stepSelect().options].map((option) => option.value)).toContain('2.5');
    expect([...stepSelect().options].map((option) => option.text.trim())).toContain('2,5 kg');

    const options = component().stepOptionsFor({ ...BACK_SQUAT, weightStepKg: 3.75 });

    expect(options).toContain(3.75);
    expect(options).toEqual([...options].sort((a: number, b: number) => a - b));
  });

  it('dodavanje vežbe šalje primarnu i sekundarne grupe, i zatvara formu', () => {
    load();

    component().toggleAdd();
    fixture.detectChanges();
    expect(component().addOpen()).toBe(true);

    component().exerciseForm.setValue({
      name: '  Leg Press  ',
      type: 'Compound',
      equipment: 'Machine',
      primaryMuscle: 'Quads',
    });
    component().toggleSecondary('Glutes');
    component().saveExercise();

    const request = http.expectOne(
      (candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'POST',
    );

    expect(request.request.body.name).toBe('Leg Press');
    expect(request.request.body.muscles).toEqual([
      { muscleGroup: 'Quads', contribution: 1.0 },
      { muscleGroup: 'Glutes', contribution: 0.5 },
    ]);

    request.flush({ ...OWN, id: 'e4', name: 'Leg Press' });
    fixture.detectChanges();

    // Nova vežba je na dnu spiska, pa se forma zatvara da se spisak vidi.
    expect(component().addOpen()).toBe(false);
    expect(component().exerciseSaved()).toContain('Leg Press');
  });

  it('primarna grupa se ne šalje i kao sekundarna', () => {
    load();

    component().toggleAdd();
    component().exerciseForm.setValue({
      name: 'Front Squat',
      type: 'Compound',
      equipment: 'Barbell',
      primaryMuscle: 'Quads',
    });
    // Ista grupa dodirnuta i kao sekundarna - u zahtevu sme da stoji samo jednom.
    component().toggleSecondary('Quads');
    component().saveExercise();

    const request = http.expectOne(
      (candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'POST',
    );

    expect(request.request.body.muscles).toEqual([{ muscleGroup: 'Quads', contribution: 1.0 }]);

    request.flush({ ...OWN, name: 'Front Squat' });
  });

  it('nevažeća forma ne šalje zahtev', () => {
    load();

    component().toggleAdd();
    component().exerciseForm.setValue({
      name: '',
      type: 'Compound',
      equipment: 'Barbell',
      primaryMuscle: '',
    });
    component().saveExercise();

    // Nema zahteva; `http.verify()` u `afterEach` to potvrđuje.
    expect(component().savingExercise()).toBe(false);
  });

  // Izveštaj G9: tri razloga odbijanja naziva imala su poruke koje nisu imenovale nijedan.
  function typeName(name: string): HTMLElement | null {
    component().toggleAdd();
    fixture.detectChanges();
    component().exerciseForm.setValue({
      name,
      type: 'Compound',
      equipment: 'Barbell',
      primaryMuscle: 'Quads',
    });
    component().saveExercise();
    fixture.detectChanges();
    return fixture.nativeElement.querySelector('#ex-name-problem');
  }

  it('naziv koji već postoji se ne šalje, i poruka kaže koja vežba ga nosi', async () => {
    load();

    const problem = typeName('bench press');
    await fixture.whenStable();

    expect(problem?.textContent?.trim()).toBe('Vežba „Bench Press“ već postoji u katalogu.');
    // Na telefonu je polje iznad ekrana kad se pritisne dugme, pa fokus dovodi poruku na ekran.
    // Fokus dolazi posle iscrtavanja, pa ga čitač ekrana zatiče sa porukom (pregled #179).
    const input: HTMLInputElement = fixture.nativeElement.querySelector('#ex-name');
    expect(document.activeElement).toBe(input);
    expect(input.getAttribute('aria-invalid')).toBe('true');
    expect(input.getAttribute('aria-describedby')).toBe('ex-name-problem');
    // Nema zahteva; `http.verify()` u `afterEach` to potvrđuje.
  });

  it('predug naziv kaže granicu, a ne „Unesi naziv vežbe“', () => {
    load();

    const problem = typeName('x'.repeat(129));

    expect(problem?.textContent?.trim()).toBe('Naziv može da ima najviše 128 znakova, a ovaj ima 129.');
  });

  it('kad server ipak odbije naziv kao zauzet (409), spisak se učitava ponovo i polje kaže ko ga nosi', async () => {
    load();

    expect(typeName('Front Squat')).toBeNull();
    http
      .expectOne((candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'POST')
      .flush(
        { title: 'Request conflicts with current state.', status: 409 },
        { status: 409, statusText: 'Conflict' },
      );
    // Vežbu je u međuvremenu dodao drugi uređaj; novi spisak je sadrži.
    http
      .expectOne((candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'GET')
      .flush([BACK_SQUAT, BENCH, OWN, { ...OWN, id: 'e5', name: 'Front Squat' }]);
    fixture.detectChanges();
    await fixture.whenStable();

    const problem = fixture.nativeElement.querySelector('#ex-name-problem');
    expect(problem?.textContent?.trim()).toBe('Vežba „Front Squat“ već postoji u katalogu.');
    expect(document.activeElement).toBe(fixture.nativeElement.querySelector('#ex-name'));
    expect(component().exerciseError()).toBeNull();
  });

  it('ako ni novi spisak ne objasni 409, poruka kaže da naziv postoji, a ne opšte stanje', () => {
    load();

    typeName('Front Squat');
    http
      .expectOne((candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'POST')
      .flush(
        { title: 'Request conflicts with current state.', status: 409 },
        { status: 409, statusText: 'Conflict' },
      );
    http
      .expectOne((candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'GET')
      .flush('', { status: 0, statusText: 'Unknown Error' });

    expect(component().exerciseError()).toBe('Vežba sa tim nazivom već postoji. Izaberi drugi naziv.');
  });

  it('ako novi spisak stigne, a naziva u njemu nema, poruka ipak kaže da naziv postoji', () => {
    load();

    typeName('Front Squat');
    http
      .expectOne((candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'POST')
      .flush(
        { title: 'Request conflicts with current state.', status: 409 },
        { status: 409, statusText: 'Conflict' },
      );
    // Baza poredi velika i mala slova drugačije od pregledača, pa novi spisak ne objašnjava odbijanje.
    http
      .expectOne((candidate) => candidate.url.endsWith('/exercises') && candidate.method === 'GET')
      .flush([BACK_SQUAT, BENCH, OWN]);

    expect(component().exerciseError()).toBe('Vežba sa tim nazivom već postoji. Izaberi drugi naziv.');
  });

  it('polje dobija fokus tek kad već nosi poruku, da je čitač ekrana pročita', async () => {
    load();

    component().toggleAdd();
    fixture.detectChanges();
    const input: HTMLInputElement = fixture.nativeElement.querySelector('#ex-name');
    let describedByAtFocus: string | null = 'not focused';
    input.addEventListener('focus', () => (describedByAtFocus = input.getAttribute('aria-describedby')));

    component().exerciseForm.setValue({
      name: 'bench press',
      type: 'Compound',
      equipment: 'Barbell',
      primaryMuscle: 'Quads',
    });
    component().saveExercise();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(describedByAtFocus).toBe('ex-name-problem');
  });

  it('ispravan naziv nema ni poruku ni oznaku greške', () => {
    load();

    component().toggleAdd();
    fixture.detectChanges();
    component().exerciseForm.controls.name.setValue('Front Squat');
    component().exerciseForm.controls.name.markAsTouched();
    fixture.detectChanges();

    const input: HTMLInputElement = fixture.nativeElement.querySelector('#ex-name');
    expect(input.hasAttribute('aria-invalid')).toBe(false);
    expect(input.hasAttribute('aria-describedby')).toBe(false);
    expect(fixture.nativeElement.querySelector('#ex-name-problem')).toBeNull();
  });

  describe('izmena i arhiviranje sopstvene vežbe', () => {
    const LEG = {
      ...OWN,
      isArchived: false,
      isInUse: false,
      muscles: [
        { muscleGroup: 'Quads', contribution: 1 },
        { muscleGroup: 'Glutes', contribution: 0.5 },
      ],
    };
    const page = () => fixture.nativeElement as HTMLElement;
    const settle = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
    };
    const button = (text: string) =>
      [...page().querySelectorAll('button')].find(
        (item) => item.getAttribute('aria-label') === text || item.textContent!.trim() === text,
      );
    const press = async (text: string) => {
      button(text)!.click();
      await settle();
    };
    const field = <T extends HTMLElement>(id: string) => page().querySelector<T>(`#${id}`)!;
    const open = async (own: object) => {
      load([BACK_SQUAT, own]);
      document.body.appendChild(page());
      await settle();
    };

    it('sistemska vežba nema ni izmenu ni arhiviranje', async () => {
      await open(LEG);
      expect(page().querySelectorAll('.own-actions').length).toBe(1);
      expect(button('Izmeni vežbu Back Squat')).toBeUndefined();
    });

    it('forma se otvara sa onim što vežba nosi, i šalje celu vežbu', async () => {
      await open(LEG);
      await press('Izmeni vežbu Hack Squat');
      expect(document.activeElement!.id).toBe('ex-name');
      expect(field<HTMLInputElement>('ex-name').value).toBe('Hack Squat');
      // Sopstveni naziv nije zauzet.
      expect(component().nameProblem()).toBeNull();
      expect(field<HTMLSelectElement>('ex-type').disabled).toBe(false);

      const name = field<HTMLInputElement>('ex-name');
      name.value = 'Pendulum Squat';
      name.dispatchEvent(new Event('input'));
      await press('Sačuvaj izmene');
      const request = http.expectOne((item) => item.method === 'PUT' && item.url.endsWith('/exercises/e3'));
      expect(request.request.body).toEqual({
        name: 'Pendulum Squat',
        type: 'Compound',
        equipment: 'Barbell',
        muscles: LEG.muscles,
      });
      request.flush({ ...LEG, name: 'Pendulum Squat' });
      await settle();

      expect(page().textContent).toContain('Vežba "Pendulum Squat" je izmenjena.');
      expect(field('ex-name')).toBeNull();
      expect(document.activeElement!.getAttribute('aria-label')).toBe('Izmeni vežbu Pendulum Squat');
    });

    it('vežba iz plana zadržava tip i to da se radi sa teretom, a tip se i dalje šalje', async () => {
      await open({ ...LEG, isInUse: true });
      await press('Izmeni vežbu Hack Squat');
      expect(field<HTMLSelectElement>('ex-type').disabled).toBe(true);
      expect(page().textContent).toContain('Tip se više ne menja');
      const equipment = [...field<HTMLSelectElement>('ex-equipment').options].map((option) => option.value);
      expect(equipment).toEqual(['Barbell', 'Dumbbell', 'Machine', 'Cable']);
      await press('Sačuvaj izmene');
      const request = http.expectOne((item) => item.method === 'PUT');
      expect(request.request.body.type).toBe('Compound');
      request.flush(LEG);

      // Nova vežba posle toga opet bira tip, i kreće od praznog.
      await settle();
      await press('Dodaj vežbu');
      expect(field<HTMLSelectElement>('ex-type').disabled).toBe(false);
      expect(field<HTMLInputElement>('ex-name').value).toBe('');
      expect(page().textContent).toContain('Nova vežba');
    });

    it('„Odustani" ne menja ništa i vraća na red vežbe', async () => {
      await open(LEG);
      await press('Izmeni vežbu Hack Squat');
      await press('Odustani');
      expect(field('ex-name')).toBeNull();
      expect(document.activeElement!.id).toBe('own-e3');
    });

    it('arhivirana prelazi u svoj spisak, ne broji se, i može da se vrati', async () => {
      await open(LEG);
      await press('Arhiviraj vežbu Hack Squat');
      const request = http.expectOne((item) => item.url.endsWith('/exercises/e3/archived'));
      expect(request.request.body).toEqual({ archived: true });
      request.flush({ ...LEG, isArchived: true });
      await settle();

      expect(page().textContent).toContain('Arhivirane vežbe');
      expect(component().totalCount()).toBe(1);
      expect(component().customCount()).toBe(0);
      expect(document.activeElement!.getAttribute('aria-label')).toBe('Vrati vežbu Hack Squat');

      await press('Vrati vežbu Hack Squat');
      http.expectOne((item) => item.url.endsWith('/archived')).flush(LEG);
      await settle();
      expect(page().textContent).not.toContain('Arhivirane vežbe');
    });

    it('odlazak sa ekrana ne prekida upis, a odgovor ne baca grešku', async () => {
      await open(LEG);
      await press('Arhiviraj vežbu Hack Squat');
      const request = http.expectOne((item) => item.url.endsWith('/archived'));
      fixture.destroy();

      expect(request.cancelled).toBe(false);
      request.flush({ ...LEG, isArchived: true });
      expect(component().archivedExercises().length).toBe(1);
    });

    /** Spor odgovor na jednu vežbu je zatvarao formu druge, zajedno sa otkucanim. */
    it('dok se jedna vežba čuva, druga ne može da se otvori ni arhivira', async () => {
      load([LEG, { ...LEG, id: 'e4', name: 'Pendulum' }]);
      document.body.appendChild(page());
      await settle();
      await press('Izmeni vežbu Hack Squat');
      await press('Sačuvaj izmene');
      for (const label of ['Izmeni vežbu Pendulum', 'Arhiviraj vežbu Pendulum', 'Zatvori formu za vežbu']) {
        expect(button(label)!.disabled).toBe(true);
      }
      component().startEdit(LEG);
      component().toggleAdd();
      component().setArchived(LEG, true);
      http.expectOne((item) => item.method === 'PUT').flush(LEG);
      await settle();
      expect(button('Izmeni vežbu Pendulum')!.disabled).toBe(false);
    });

    it('odgovor na arhiviranje ne otima fokus onome ko kuca u otvorenoj formi', async () => {
      load([LEG, { ...LEG, id: 'e4', name: 'Pendulum' }]);
      document.body.appendChild(page());
      await settle();
      await press('Izmeni vežbu Pendulum');
      await press('Arhiviraj vežbu Hack Squat');
      field('ex-name').focus();
      http.expectOne((item) => item.url.endsWith('/archived')).flush({ ...LEG, isArchived: true });
      await settle();
      expect(document.activeElement!.id).toBe('ex-name');
    });

    it('dok se vežba arhivira, njena forma ne može da se sačuva, a posle zatvaranja fokus ide na „Vrati“', async () => {
      await open(LEG);
      await press('Izmeni vežbu Hack Squat');
      await press('Arhiviraj vežbu Hack Squat');
      expect(button('Sačuvaj izmene')!.disabled).toBe(true);
      component().saveExercise();
      http.expectNone((item) => item.method === 'PUT' && !item.url.endsWith('/archived'));

      field('ex-name').focus();
      http.expectOne((item) => item.url.endsWith('/archived')).flush({ ...LEG, isArchived: true });
      await settle();
      expect(page().querySelector('#ex-name')).toBeNull();
      expect(document.activeElement).toBe(button('Vrati vežbu Hack Squat'));
    });

    it('sopstvena vežba može da bude na vreme', async () => {
      await open(LEG);
      await press('Izmeni vežbu Hack Squat');
      field<HTMLSelectElement>('ex-type').value = 'Timed';
      field('ex-type').dispatchEvent(new Event('change'));
      await settle();
      await press('Sačuvaj izmene');

      const sent = http.expectOne((item) => item.method === 'PUT');
      expect(sent.request.body.type).toBe('Timed');
      sent.flush({ ...LEG, type: 'Timed' });
      await settle();
      http.match((item) => item.url.endsWith('/exercises')).forEach((item) => item.flush([BACK_SQUAT, LEG]));
    });

    it('vežba koja je u međuvremenu ušla u plan dobija zaključan tip i razlog, a ostalo otkucano ostaje', async () => {
      await open(LEG);
      await press('Izmeni vežbu Hack Squat');
      const type = async (id: string, value: string, event: string) => {
        field<HTMLInputElement>(id).value = value;
        field(id).dispatchEvent(new Event(event));
        await settle();
      };
      await type('ex-type', 'Isolation', 'change');
      await type('ex-name', 'Pendulum', 'input');
      await press('Sačuvaj izmene');
      http
        .expectOne((item) => item.method === 'PUT')
        .flush({ title: 'Validation failed.' }, { status: 400, statusText: 'x' });
      http.expectOne((item) => item.url.endsWith('/exercises')).flush([BACK_SQUAT, { ...LEG, isInUse: true }]);
      await settle();

      expect(field<HTMLSelectElement>('ex-type').disabled).toBe(true);
      expect(field<HTMLSelectElement>('ex-type').value).toBe('Compound');
      expect(field<HTMLInputElement>('ex-name').value).toBe('Pendulum');
      expect(page().querySelector('[role="alert"]')!.textContent).toContain('u međuvremenu ušla u plan ili šablon');
    });

    it('pretraga koju nose samo arhivirane ne tvrdi da vežbe nema', async () => {
      await open({ ...LEG, isArchived: true });
      component().setFilter('hack');
      await settle();
      expect(page().textContent).toContain('Pretrazi odgovaraju samo arhivirane vežbe, ispod.');
      component().setFilter('nepostojeća');
      await settle();
      expect(page().textContent).toContain('Nema vežbe koja odgovara pretrazi.');
    });

    it('neuspelo arhiviranje kaže da vežba nije arhivirana', async () => {
      await open(LEG);
      await press('Arhiviraj vežbu Hack Squat');
      http.expectOne((item) => item.url.endsWith('/archived')).flush(null, { status: 500, statusText: 'x' });
      await settle();
      expect(page().querySelector('[role="alert"]')!.textContent).toContain('Vežba nije arhivirana.');
      expect(button('Arhiviraj vežbu Hack Squat')!.disabled).toBe(false);
    });
  });
});
