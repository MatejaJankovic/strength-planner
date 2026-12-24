import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { CustomTemplates } from './custom-templates';

/**
 * Editor ličnog šablona radi nad ugnježdenim spiskom (dani, pa vežbe u danu), a takav
 * spisak je lako pogrešno adresirati: u ugnježdenom `@for` je `$index` indeks unutrašnje
 * petlje, ne spoljašnje. Prva verzija je zbog toga iz drugog dana brisala vežbu prvog.
 *
 * Ovi testovi ne proveravaju izgled nego adresiranje i pravila koja server posle odbija,
 * jer se to dvoje ne vidi na snimku ekrana.
 */
describe('CustomTemplates - editor ličnog šablona', () => {
  let fixture: ComponentFixture<CustomTemplates>;
  let http: HttpTestingController;

  /** Katalog vežbi koji ekran nudi u padajućem meniju. */
  const exercises = [
    { id: 'ex-squat', name: 'Back Squat' },
    { id: 'ex-bench', name: 'Bench Press' },
    { id: 'ex-row', name: 'Barbell Row' },
    { id: 'ex-raise', name: 'Lateral Raise', type: 'Isolation' },
    { id: 'ex-plank', name: 'Plank', type: 'Timed' },
  ];

  /** Spisak iz čarobnjaka: lični idu prvi, pa ugrađeni. */
  const offered = [
    { key: 'custom:x', name: 'Moj', isCustom: true, note: null, days: [] },
    { key: 'upper-lower', name: 'Upper/Lower', isCustom: false, note: 'Ispod minimuma.', days: [] },
  ];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [CustomTemplates],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CustomTemplates);

    // Konstruktor odmah učitava šablone i vežbe.
    http.expectOne((request) => request.url.endsWith('/templates/custom')).flush([]);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush(exercises);
    http.expectOne((request) => request.url.endsWith('/templates')).flush(offered);

    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  /** Pristup zaštićenim članovima komponente; test je jedini koji to radi. */
  function component(): any {
    return fixture.componentInstance as any;
  }

  function buildTwoDays(): void {
    const instance = component();
    instance.startNew();
    instance.addDay();

    instance.addExercise(0, 'ex-squat');
    instance.addExercise(1, 'ex-bench');
  }

  /** Ranije je jedno dugme na dnu strane samo otvaralo ekran Plan, bez čarobnjaka i bez šablona. */
  it('„Napravi plan" otvara čarobnjak sa baš tim šablonom', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    component().templates.set([
      { id: 'prvi', name: 'A', days: [] },
      { id: 'drugi', name: 'B', days: [] },
    ]);
    fixture.detectChanges();
    const buttons = [...fixture.nativeElement.querySelectorAll('button')].filter((item: HTMLElement) =>
      item.textContent!.includes('Napravi plan'),
    ) as HTMLButtonElement[];
    buttons[1].click();

    expect(navigate).toHaveBeenCalledWith(['/plan'], { queryParams: { novi: 1, sablon: 'custom:drugi' } });
  });

  const page = () => fixture.nativeElement as HTMLElement;

  /** Kopija sačuvana pre prevoda nosi „Day A“, a plan i trening ga pišu kao „Dan A“. */
  it('ranije kopiran dan ima isto ime u spisku i u editoru kao na treningu', async () => {
    const saved = { id: 'prvi', name: 'Moj', days: [{ id: 'd1', name: 'Day A', exercises: [] }] };
    component().templates.set([saved]);
    fixture.detectChanges();
    expect(page().querySelector('.tday__name')!.textContent).toBe('Dan A');

    component().startEdit(saved);
    await settle();
    expect(component().days()[0].name).toBe('Dan A');
    expect(page().textContent!.replace(/\s+/g, ' ')).toContain('1 dan · 0 vežbi');
  });

  const settle = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
  };
  const button = (text: string) =>
    [...page().querySelectorAll('button')].find((item) => item.textContent!.includes(text))!;

  describe('kopija ugrađenog šablona', () => {
    const copy = {
      name: 'Upper/Lower',
      days: [
        {
          name: 'Day A',
          exercises: [
            { exerciseId: 'ex-bench', sets: 4, repRangeMin: 3, repRangeMax: 6, secondsMin: null, secondsMax: null },
            { exerciseId: 'ex-raise', sets: 4, repRangeMin: 10, repRangeMax: 20, secondsMin: null, secondsMax: null },
          ],
        },
      ],
    };

    async function ask(goal: string) {
      document.body.appendChild(page());
      await settle();
      const choose = (id: string, value: string) => {
        const field = page().querySelector<HTMLSelectElement>(id)!;
        field.value = value;
        field.dispatchEvent(new Event('change'));
      };
      expect([...page().querySelectorAll('#copy-template option')].map((item) => item.textContent)).toEqual([
        'Izaberi šablon…',
        'Upper/Lower',
      ]);
      expect(button('Kopiraj i izmeni').disabled).toBe(true);
      choose('#copy-template', 'upper-lower');
      choose('#copy-goal', goal);
      await settle();
      button('Kopiraj i izmeni').click();
      await settle();
      return http.expectOne((request) => request.url.endsWith('/templates/upper-lower/copy'));
    }

    it('otvara editor sa brojevima za izabran cilj, a šablon nastaje tek čuvanjem', async () => {
      const request = await ask('0');
      expect(request.request.params.get('goal')).toBe('0');
      request.flush(copy);
      await settle();

      expect(page().querySelector<HTMLInputElement>('#tpl-name')!.value).toBe('Upper/Lower (moj)');
      expect(page().textContent).toContain('Kopija šablona Upper/Lower, snaga.');
      expect(page().querySelector<HTMLInputElement>('#rmax-0-0')!.value).toBe('6');
      expect(document.activeElement!.id).toBe('editor-title');

      button('Sačuvaj šablon').click();
      const save = http.expectOne((item) => item.method === 'POST' && item.url.endsWith('/templates/custom'));
      // Ime dana postaje vežbačevo, pa se čuva onako kako ga je video.
      expect(save.request.body).toEqual({ ...copy, name: 'Upper/Lower (moj)', days: [{ ...copy.days[0], name: 'Dan A' }] });
    });

    it('odgovor koji zakasni ne zamenjuje ono što je u međuvremenu otvoreno', async () => {
      const request = await ask('1');
      component().startNew();

      expect(request.cancelled).toBe(true);
      expect(component().copying()).toBe(false);
    });

    it('odlazak sa ekrana prekida kopiranje', async () => {
      const request = await ask('1');
      fixture.destroy();

      expect(request.cancelled).toBe(true);
    });

    it('upozorenje šablona se vidi čim je izabran, jer ga kopija ne nosi', async () => {
      await settle();
      expect(page().querySelector('#copy-note')).toBeNull();
      component().copyKey.set('upper-lower');
      await settle();

      expect(page().querySelector('#copy-note')!.textContent).toBe('Ispod minimuma.');
      expect(page().querySelector('#copy-template')!.getAttribute('aria-describedby')).toBe('copy-note');
    });

    it('neuspeh se vidi i može da se ponovi, a nov šablon ne nosi oznaku kopije', async () => {
      (await ask('1')).flush(null, { status: 500, statusText: 'x' });
      await settle();
      expect(page().querySelector('[role="alert"]')).not.toBeNull();
      expect(button('Kopiraj i izmeni').disabled).toBe(false);

      button('Kopiraj i izmeni').click();
      http.expectOne((item) => item.url.endsWith('/copy')).flush(copy);
      await settle();
      button('Odustani').click();
      await settle();
      // Meni pokazuje ono što će dugme kopirati.
      expect(page().querySelector<HTMLSelectElement>('#copy-template')!.value).toBe('upper-lower');
      component().startNew();
      await settle();
      expect(page().textContent).not.toContain('Kopija šablona');
    });
  });

  describe('redosled vežbi', () => {
    const names = () => [...page().querySelectorAll('.exrow__name')].map((item) => item.textContent);
    const move = async (label: string) => {
      page().querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!.click();
      await settle();
    };

    beforeEach(async () => {
      document.body.appendChild(page());
      const instance = component();
      instance.startNew();
      for (const id of ['ex-squat', 'ex-bench', 'ex-row']) {
        instance.addExercise(0, id);
      }
      instance.setExerciseNumber(0, 2, 'sets', '7');
      await settle();
    });

    it('vežba se pomera sa svojim brojevima, a fokus ide za njom', async () => {
      await move('Pomeri gore: Barbell Row');
      expect(names()).toEqual(['Back Squat', 'Barbell Row', 'Bench Press']);
      expect(document.activeElement!.getAttribute('aria-label')).toBe('Pomeri gore: Barbell Row');
      expect([...page().querySelectorAll('[role="status"]')].map((item) => item.textContent)).toContain(
        'Barbell Row: 2. od 3',
      );

      await move('Pomeri gore: Barbell Row');
      expect(names()).toEqual(['Barbell Row', 'Back Squat', 'Bench Press']);
      expect(page().querySelector<HTMLInputElement>('#sets-0-0')!.value).toBe('7');
      // Na vrhu je „gore" ugašeno, pa bi fokus nestao.
      expect(document.activeElement!.getAttribute('aria-label')).toBe('Pomeri dole: Barbell Row');
    });

    /** Dodir strelice prvo potvrdi polje, pa ih razmeni, a između ne mora da bude iscrtavanja. */
    it('broj otkucan neposredno pre strelice ostaje uz svoju vežbu', async () => {
      const sets = page().querySelector<HTMLInputElement>('#sets-0-0')!;
      sets.value = '5';
      sets.dispatchEvent(new Event('change'));
      await move('Pomeri dole: Back Squat');

      expect(names()).toEqual(['Bench Press', 'Back Squat', 'Barbell Row']);
      const shown = [0, 1, 2].map((row) => page().querySelector<HTMLInputElement>(`#sets-0-${row}`)!.value);
      expect(shown).toEqual(component().days()[0].exercises.map((exercise: any) => String(exercise.sets)));
      expect(shown[1]).toBe('5');
    });

    it('broj otkucan neposredno pre uklanjanja dana ne ostaje uz sledeći dan', async () => {
      const instance = component();
      for (const dayIndex of [1, 2]) {
        instance.addDay();
        instance.addExercise(dayIndex, 'ex-squat');
      }
      await settle();
      const sets = page().querySelector<HTMLInputElement>('#sets-1-0')!;
      sets.value = '5';
      sets.dispatchEvent(new Event('change'));
      instance.removeDay(0);
      await settle();

      const shown = [0, 1].map((day) => page().querySelector<HTMLInputElement>(`#sets-${day}-0`)!.value);
      expect(shown).toEqual(['5', '3']);
    });

    it('na dnu fokus prelazi na „gore", a krajnja dugmad su ugašena', async () => {
      await move('Pomeri dole: Bench Press');
      expect(document.activeElement!.getAttribute('aria-label')).toBe('Pomeri gore: Bench Press');
      const off = [...page().querySelectorAll<HTMLButtonElement>('.exrow button:disabled')];
      expect(off.map((item) => item.getAttribute('aria-label'))).toEqual([
        'Pomeri gore: Back Squat',
        'Pomeri dole: Bench Press',
      ]);
    });

    it('jedna vežba u danu nema dugmad za pomeranje', async () => {
      component().removeExercise(0, 0);
      component().removeExercise(0, 0);
      await settle();
      expect(page().querySelector('[aria-label^="Pomeri"]')).toBeNull();
    });
  });

  it('arhivirana vežba se ne nudi, a u šablonu koji je već ima zadržava naziv', () => {
    const instance = component();
    instance.exercises.set([...exercises, { id: 'ex-old', name: 'Stara', isArchived: true }]);
    instance.startNew();
    instance.addExercise(0, 'ex-old');
    instance.addDay();

    expect(instance.availableFor(1).map((item: any) => item.id)).not.toContain('ex-old');
    expect(instance.exerciseName('ex-old')).toBe('Stara');
  });

  it('menja vežbu u danu koji je zaista izabran', () => {
    const instance = component();
    buildTwoDays();

    instance.setExerciseNumber(1, 0, 'sets', '7');

    // Drugi dan je dobio izmenu, prvi je ostao netaknut. Sa pogrešnim indeksom bi bilo
    // obrnuto, a oba dana imaju po jednu vežbu pa se greška ne bi videla po dužini spiska.
    expect(instance.days()[1].exercises[0].sets).toBe(7);
    expect(instance.days()[0].exercises[0].sets).toBe(3);
  });

  it('briše vežbu iz dana koji je zaista izabran', () => {
    const instance = component();
    buildTwoDays();

    instance.removeExercise(1, 0);

    expect(instance.days()[0].exercises.length).toBe(1);
    expect(instance.days()[1].exercises.length).toBe(0);
  });

  it('drži serije i ponavljanja unutar granica koje propis nedelje ume da izrazi', () => {
    const instance = component();
    instance.startNew();
    instance.addExercise(0, 'ex-squat');

    instance.setExerciseNumber(0, 0, 'sets', '99');
    instance.setExerciseNumber(0, 0, 'repRangeMax', '40');

    expect(instance.days()[0].exercises[0].sets).toBe(10);
    expect(instance.days()[0].exercises[0].repRangeMax).toBe(12);

    instance.setExerciseNumber(0, 0, 'sets', '0');
    expect(instance.days()[0].exercises[0].sets).toBe(2);
  });

  /**
   * Izolacija ima svoj opseg, 10-20, i sme do 20; složena vežba ostaje do 12, jer iznad
   * toga iz serije nema procene maksimuma. Server odbija isto, pa ovo samo sprečava da
   * korisnik to sazna tek na čuvanju.
   */
  it('izolacija kreće od 10-20 i sme do 20, složena vežba do 12', () => {
    const instance = component();
    instance.startNew();
    instance.addExercise(0, 'ex-raise');
    instance.addExercise(0, 'ex-squat');

    const [raise, squat] = instance.days()[0].exercises;
    expect([raise.repRangeMin, raise.repRangeMax]).toEqual([10, 20]);
    expect([squat.repRangeMin, squat.repRangeMax]).toEqual([8, 12]);

    instance.setExerciseNumber(0, 0, 'repRangeMax', '25');
    instance.setExerciseNumber(0, 1, 'repRangeMax', '15');

    expect(instance.days()[0].exercises[0].repRangeMax).toBe(20);
    expect(instance.days()[0].exercises[1].repRangeMax).toBe(12);
  });

  /** Vežba na vreme traži sekunde: ponavljanja su 0, a server odbija red u obe jedinice ili ni u jednoj. */
  it('vežba na vreme kreće od 30-60 s, drži svoje granice i šalje sekunde', () => {
    const instance = component();
    instance.startNew();
    instance.addExercise(0, 'ex-plank');
    instance.addExercise(0, 'ex-squat');
    fixture.detectChanges();

    const labels = () =>
      [...fixture.nativeElement.querySelectorAll('.field--reps .field__label')].map((label: Element) => label.textContent!.trim());
    expect(labels()).toEqual(['Trajanje (s)', 'Ponavljanja']);

    const [from, to] = [...fixture.nativeElement.querySelectorAll('.reprange input')] as HTMLInputElement[];
    expect([from.value, to.value, from.min, to.max]).toEqual(['30', '60', '5', '600']);
    from.value = '90';
    from.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('„Od“ (90) je veće od „do“ (60).');
    expect(instance.canSave()).toBe(false);

    to.value = '900';
    to.dispatchEvent(new Event('change'));
    instance.name.set('Moj');
    instance.save();
    const sent = http.expectOne((candidate) => candidate.method === 'POST' && candidate.url.endsWith('/templates/custom'));
    expect(sent.request.body.days[0].exercises).toEqual([
      { exerciseId: 'ex-plank', sets: 3, repRangeMin: 0, repRangeMax: 0, secondsMin: 90, secondsMax: 600 },
      { exerciseId: 'ex-squat', sets: 3, repRangeMin: 8, repRangeMax: 12, secondsMin: null, secondsMax: null },
    ]);
    sent.flush({ id: 't1', key: 'custom:t1', name: 'Moj', days: [] });
    http.expectOne((candidate) => candidate.url.endsWith('/templates/custom')).flush([]);
  });

  it('sačuvan šablon pokazuje sekunde, a izmena ih zadržava', () => {
    const instance = component();
    const template = {
      id: 't1', key: 'custom:t1', name: 'Moj',
      days: [{ name: 'A', exercises: [
        { exerciseId: 'ex-plank', exerciseName: 'Plank', sets: 3, repRangeMin: 0, repRangeMax: 0, secondsMin: 20, secondsMax: 40 },
      ] }],
    };
    instance.templates.set([template]);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('3×20–40 s');

    instance.startEdit(template);
    expect(instance.days()[0].exercises[0]).toMatchObject({ secondsMin: 20, secondsMax: 40 });
  });

  /**
   * Odbijen unos mora da nestane i iz polja. Kad je vrednost u modelu već na granici,
   * signal se ne menja, pa Angular polje ne prepisuje - i ostao bi broj koji plan nikad
   * neće dobiti.
   */
  it('vraća u polje vrednost na koju je unos sveden', () => {
    const instance = component();
    instance.startNew();
    instance.addExercise(0, 'ex-squat');

    const input = document.createElement('input');
    input.value = '15';
    instance.setExerciseNumber(0, 0, 'repRangeMax', input.value, input);

    expect(instance.days()[0].exercises[0].repRangeMax).toBe(12);
    expect(input.value).toBe('12');
  });

  /**
   * G4: susedna granica se više ne pomera sama. Pomerala se u istom tapu kojim se šablon čuva
   * (polje se potvrdi tek kad ga dodir napusti), pa je ekran pokazivao 12-8, a sačuvano je 3×8.
   * Obrnut opseg sada ostaje kako je otkucan, red to kaže, a čuvanje čeka ispravku.
   */
  it('obrnut opseg ostaje kako je otkucan i zaustavlja čuvanje dok se ne ispravi', () => {
    const instance = component();
    instance.startNew();
    instance.name.set('Moj plan');
    instance.addExercise(0, 'ex-squat');

    instance.setExerciseNumber(0, 0, 'repRangeMin', '12');
    instance.setExerciseNumber(0, 0, 'repRangeMax', '8');

    const exercise = instance.days()[0].exercises[0];
    expect([exercise.repRangeMin, exercise.repRangeMax]).toEqual([12, 8]);
    expect(instance.canSave()).toBe(false);
    expect(instance.saveBlockedReason()).toContain('„od“ veće od „do“');

    fixture.detectChanges();
    const message = fixture.nativeElement.querySelector('.field__error');
    expect(message?.textContent).toContain('„Od“ (12) je veće od „do“ (8).');

    instance.save();
    http.expectNone((request) => request.url.includes('/templates/custom') && request.method === 'POST');

    instance.setExerciseNumber(0, 0, 'repRangeMin', '6');
    expect(instance.canSave()).toBe(true);
  });

  it('ne nudi vežbu koju dan već ima', () => {
    const instance = component();
    instance.startNew();
    instance.addExercise(0, 'ex-squat');

    const offered = instance.availableFor(0).map((exercise: { id: string }) => exercise.id);

    expect(offered).not.toContain('ex-squat');
    expect(offered).toContain('ex-bench');
  });

  it('ne dozvoljava čuvanje dva dana istog naziva', () => {
    const instance = component();
    buildTwoDays();

    instance.setDayName(1, instance.days()[0].name);
    instance.name.set('Moj plan');

    // Naziv dana postaje oznaka treninga po kojoj deload prepoznaje dan, pa dva ista
    // znače da se polazni broj serija čita iz pogrešnog treninga.
    expect(instance.canSave()).toBe(false);
    expect(instance.saveBlockedReason()).toContain('razlikuju');
  });

  it('novi dan dobija slobodan naziv', () => {
    const instance = component();
    instance.startNew();
    instance.setDayName(0, 'Dan 2');
    instance.addDay();

    const names = instance.days().map((day: { name: string }) => day.name);

    expect(new Set(names).size).toBe(names.length);
  });

  it('ne dozvoljava čuvanje dana bez ijedne vežbe', () => {
    const instance = component();
    instance.startNew();
    instance.name.set('Moj plan');

    expect(instance.canSave()).toBe(false);
    expect(instance.saveBlockedReason()).toContain('vežbu');
  });

  it('šalje dane i vežbe onim redom kojim su unete', () => {
    const instance = component();
    buildTwoDays();
    instance.addExercise(0, 'ex-row');
    instance.name.set('Moj plan');

    instance.save();

    const request = http.expectOne(
      (candidate) => candidate.url.endsWith('/templates/custom') && candidate.method === 'POST',
    );

    expect(request.request.body.name).toBe('Moj plan');
    expect(request.request.body.days.length).toBe(2);
    expect(request.request.body.days[0].exercises.map((item: any) => item.exerciseId)).toEqual([
      'ex-squat',
      'ex-row',
    ]);
    expect(request.request.body.days[1].exercises[0].exerciseId).toBe('ex-bench');

    request.flush({ id: 't1', key: 'custom:t1', name: 'Moj plan', days: [] });

    // Posle čuvanja ekran se osvežava. Spisak vežbi tada NE ide ponovo na mrežu:
    // ExerciseService ga kešira posle prvog učitavanja i vraća iz signala.
    http.expectOne((candidate) => candidate.url.endsWith('/templates/custom')).flush([]);
  });

  /** Odgovor kojim server odbija svaku radnju nad šablonom; u produkciji ne nosi razlog. */
  const refusal = {
    title: 'Mesocycle generation failed.',
    detail: 'Mesocycle generation failed.',
    status: 400,
  };

  it('odbijeno brisanje govori o šablonu i o bloku koji ga čeka', () => {
    const instance = component();

    instance.confirmDelete('t1');
    http
      .expectOne((candidate) => candidate.method === 'DELETE')
      .flush(refusal, { status: 400, statusText: 'Bad Request' });

    expect(instance.saveError()).toContain('Šablon nije obrisan');
    expect(instance.saveError()).toContain('blok');
    expect(instance.saveError()).not.toContain('Blok nije mogao da se napravi');
  });

  it('odbijena izmena kaže da šablon nije sačuvan i ostavlja editor otvoren', () => {
    const instance = component();
    instance.startEdit({
      id: 't1',
      key: 'custom:t1',
      name: 'Moj plan',
      days: [
        {
          name: 'Dan 1',
          exercises: [
            {
              exerciseId: 'ex-squat',
              exerciseName: 'Back Squat',
              sets: 3,
              repRangeMin: 8,
              repRangeMax: 12,
            },
          ],
        },
      ],
    });

    instance.save();
    http
      .expectOne((candidate) => candidate.method === 'PUT')
      .flush(refusal, { status: 400, statusText: 'Bad Request' });

    expect(instance.saveError()).toContain('Šablon nije sačuvan');
    expect(instance.saveError()).toContain('obrisan');
    expect(instance.editingId()).toBe('t1');
  });

  it('odbijeno pravljenje pominje najveći broj šablona', () => {
    const instance = component();
    buildTwoDays();
    instance.name.set('Moj plan');

    instance.save();
    http
      .expectOne((candidate) => candidate.method === 'POST')
      .flush(refusal, { status: 400, statusText: 'Bad Request' });

    expect(instance.saveError()).toContain('najviše 20');
  });

  /** Odgovor kada je drugi zahtev u istom trenutku izmenio ili obrisao šablon. */
  const clash = { title: 'Request conflicts with current state.', status: 409 };

  it('sukob pri izmeni upozorava na zamenu, osvežava spisak i čuva uneto u editoru', () => {
    const instance = component();
    instance.startEdit({ id: 't1', key: 'custom:t1', name: 'Moj plan', days: [] });
    instance.addDay();
    instance.addExercise(0, 'ex-squat');

    instance.save();
    http
      .expectOne((candidate) => candidate.method === 'PUT')
      .flush(clash, { status: 409, statusText: 'Conflict' });
    const theirs = { id: 't1', key: 'custom:t1', name: 'Tuđa verzija', days: [] };
    http
      .expectOne((candidate) => candidate.url.endsWith('/templates/custom'))
      .flush([theirs]);

    expect(instance.saveError()).toContain('Šablon nije sačuvan');
    expect(instance.saveError()).toContain('zamenjuje');
    expect(instance.templates()).toEqual([theirs]);
    expect(instance.loading()).toBe(false);
    expect(instance.editingId()).toBe('t1');
    expect(instance.days().length).toBe(1);
  });

  it('poruka o neuspelom čuvanju stoji neposredno iznad dugmeta, i to samo tu', () => {
    const instance = component();
    instance.startEdit({ id: 't1', key: 'custom:t1', name: 'Moj plan', days: [] });
    instance.addDay();
    instance.addExercise(0, 'ex-squat');

    instance.save();
    http
      .expectOne((candidate) => candidate.method === 'PUT')
      .flush(clash, { status: 409, statusText: 'Conflict' });
    http.expectOne((candidate) => candidate.url.endsWith('/templates/custom')).flush([]);
    fixture.detectChanges();

    const alerts = (fixture.nativeElement as HTMLElement).querySelectorAll('[role="alert"]');
    expect(alerts.length).toBe(1);
    expect(alerts[0].nextElementSibling?.textContent).toContain('Sačuvaj šablon');
  });

  for (const [status, when] of [
    [409, 'u istom trenutku'],
    [404, 'ranije'],
  ] as const) {
    it(`brisanje šablona obrisanog ${when} to i kaže i ponovo učitava spisak`, () => {
      const instance = component();

      instance.confirmDelete('t1');
      http
        .expectOne((candidate) => candidate.method === 'DELETE')
        .flush({ status }, { status, statusText: 'Refused' });
      http.expectOne((candidate) => candidate.url.endsWith('/templates/custom')).flush([]);

      expect(instance.saveError()).toBe('Šablon je već obrisan na drugom mestu.');
    });
  }

  it('druge greške ostaju opšte', () => {
    const instance = component();

    instance.confirmDelete('t1');
    http
      .expectOne((candidate) => candidate.method === 'DELETE')
      .flush({ title: 'Unexpected server error.' }, { status: 500, statusText: 'Server Error' });

    expect(instance.saveError()).toBe('Greška na serveru. Pokušaj ponovo.');
  });
});
