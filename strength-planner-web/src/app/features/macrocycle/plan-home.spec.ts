import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { PlanHome } from './plan-home';
import { MesocycleService } from '../../core/api/mesocycle.service';

/**
 * Plan je otkako je pravljenje mezociklusa uklonjeno **jedini** ulaz u trening, pa je i
 * jedino mesto sa kog se briše. Brisanje je nepovratno i odnosi sve odrađene serije, pa
 * ovi testovi drže dve stvari koje se na snimku ekrana ne vide: da zahtev ide na plan a ne
 * na mezociklus, i da posle njega na ekranu ne ostane ni plan ni keširani trening.
 */
describe('PlanHome - brisanje plana', () => {
  let fixture: ComponentFixture<PlanHome>;
  let http: HttpTestingController;

  const plan = {
    id: 'plan-1',
    name: 'Zima 2026',
    startDate: '2026-01-05',
    isActive: true,
    blocks: [
      {
        id: 'block-1',
        order: 1,
        goal: 1,
        templateKey: 'upper-lower',
        templateName: 'Upper/Lower',
        periodizationModel: 0,
        durationWeeks: 4,
        status: 'active',
        mesocycleId: 'meso-1',
        completedSessions: 0,
        totalSessions: 16,
      },
    ],
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [PlanHome],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PlanHome);

    // Konstruktor odmah učitava aktivan plan.
    http.expectOne((request) => request.url.endsWith('/macrocycles/active')).flush(plan);

    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  /** Pristup zaštićenim članovima komponente; test je jedini koji to radi. */
  function component(): any {
    return fixture.componentInstance as any;
  }

  it('šalje brisanje na plan, a ne na mezociklus', async () => {
    component().requestDelete();
    component().confirmDelete();

    // Ranije je ekran „Trening" brisao mezociklus, što je blok ostavljalo bez treninga -
    // pa ga je plan pri sledećem čitanju ponovo generisao i obrisano se vraćalo.
    const request = http.expectOne((item) => item.url.endsWith('/macrocycles/plan-1'));
    expect(request.request.method).toBe('DELETE');

    request.flush(null);
    await fixture.whenStable();
  });

  it('posle brisanja ne ostavlja ni plan ni keširan trening', async () => {
    const mesocycles = TestBed.inject(MesocycleService);

    component().requestDelete();
    component().confirmDelete();
    http.expectOne((item) => item.url.endsWith('/macrocycles/plan-1')).flush(null);
    await fixture.whenStable();

    expect(component().plan()).toBeNull();
    // Prazno stanje mora da se prikaže; bez ovoga bi ekran ostao na starom planu.
    expect(component().notFound()).toBe(true);
    // Trening je nestao zajedno sa planom.
    expect(mesocycles.active()).toBeNull();
  });

  it('traži potvrdu pre brisanja', () => {
    expect(component().confirmingDelete()).toBe(false);

    component().requestDelete();
    expect(component().confirmingDelete()).toBe(true);

    component().cancelDelete();
    expect(component().confirmingDelete()).toBe(false);

    // Odustajanje ne sme da pošalje nijedan zahtev.
    http.expectNone((item) => item.url.includes('/macrocycles/plan-1'));
  });

  /**
   * Nov plan gasi tekući — odluka iz sedme runde, koju uputstvo i opisuje. Ono što je
   * nedostajalo je da se to **kaže**: dugme je bez reči završavalo plan koji vežbač prati.
   * Prvobitna zamisao je da sistem tu stane i pita.
   */
  it('pita pre nego što nov plan ugasi tekući', () => {
    component().setPlanName('Nov plan');

    expect(component().confirmingTakeover()).toBe(false);

    component().submit();

    // Prvi klik ne šalje ništa — samo postavlja pitanje.
    expect(component().confirmingTakeover()).toBe(true);
    http.expectNone((item) => item.method === 'POST');

    component().submit();

    const request = http.expectOne((item) => item.url.endsWith('/macrocycles'));
    expect(request.request.method).toBe('POST');
    request.flush({ ...plan, id: 'plan-2', name: 'Nov plan' });
  });

  it('odustajanje od potvrde ne šalje zahtev i ne briše unos', () => {
    component().setPlanName('Nov plan');
    component().submit();
    component().cancelTakeover();

    expect(component().confirmingTakeover()).toBe(false);
    expect(component().planName()).toBe('Nov plan');
    http.expectNone((item) => item.url.endsWith('/macrocycles'));
  });

  it('zadržava plan na ekranu kada brisanje ne uspe', async () => {
    component().requestDelete();
    component().confirmDelete();

    http
      .expectOne((item) => item.url.endsWith('/macrocycles/plan-1'))
      .flush({ message: 'Neuspelo' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    // Plan i dalje postoji, pa mora da ostane vidljiv uz poruku o grešci.
    expect(component().plan()).not.toBeNull();
    expect(component().deleteError()).toBeTruthy();
  });
});

/**
 * Padajući meni bloka pokazuje samo naziv šablona. Ekran za mezociklus, koji je jedini
 * prikazivao koje vežbe šablon nosi, više ne postoji - pa čarobnjak mora sam da pokaže
 * sadržaj izabranog šablona.
 */
describe('PlanHome - sadržaj šablona u čarobnjaku', () => {
  let fixture: ComponentFixture<PlanHome>;
  let http: HttpTestingController;

  const templates = [
    {
      key: 'upper-lower',
      name: 'Upper/Lower',
      isCustom: false,
      note: null,
      days: [
        { name: 'Upper', exercises: ['Bench Press', 'Barbell Row'] },
        { name: 'Lower', exercises: ['Back Squat'] },
      ],
    },
    {
      key: 'custom:abc',
      name: 'Moj Upper/Lower',
      isCustom: true,
      note: null,
      days: [{ name: 'Dan 1', exercises: ['Deadlift'] }],
    },
  ];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [PlanHome],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PlanHome);

    http
      .expectOne((request) => request.url.endsWith('/macrocycles/active'))
      .flush(null, { status: 404, statusText: 'Not Found' });

    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  function component(): any {
    return fixture.componentInstance as any;
  }

  function openWizard(): void {
    component().openWizard();
    http.expectOne((request) => request.url.endsWith('/templates')).flush(templates);
    http
      .expectOne((request) => request.url.includes('/macrocycles/suggested-blocks'))
      .flush([{ goal: 1, templateKey: 'upper-lower', periodizationModel: 2 }]);
  }

  /** G5: bez datuma ili sa godinom 0001 ništa se ne šalje, a čarobnjak kaže zašto. */
  it('ne pravi plan bez ispravnog datuma početka i kaže zašto', async () => {
    openWizard();
    component().setPlanName('Nov plan');

    component().setStartDate('');
    fixture.detectChanges();
    expect(component().canSubmit()).toBe(false);
    expect(fixture.nativeElement.querySelector('#plan-start-problem')?.textContent).toContain('Izaberi datum');

    component().setStartDate('0001-01-01');
    fixture.detectChanges();
    expect(component().canSubmit()).toBe(false);
    expect(fixture.nativeElement.querySelector('#plan-start-problem')?.textContent).toContain('godinu dana');

    component().submit();
    http.expectNone((item) => item.method === 'POST');
  });

  /** G10: podrazumevani početak je današnji lokalni dan, ne UTC. */
  it('nudi današnji lokalni dan kao početak', () => {
    const today = new Date();
    const expected = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;

    expect(component().startDate()).toBe(expected);
  });

  it('deli šablone na lične i ugrađene', async () => {
    openWizard();
    await fixture.whenStable();

    expect(component().customTemplates().map((item: any) => item.key)).toEqual(['custom:abc']);
    expect(component().builtInTemplates().map((item: any) => item.key)).toEqual(['upper-lower']);
  });

  it('vraća dane izabranog šablona', async () => {
    openWizard();
    await fixture.whenStable();

    const days = component().templateDays('upper-lower');
    expect(days.map((day: any) => day.name)).toEqual(['Upper', 'Lower']);
    expect(days[0].exercises).toEqual(['Bench Press', 'Barbell Row']);
  });

  /**
   * Rezervni šablon, koji ekran koristi kada spisak ne stigne, nema dane. Prazan spisak se
   * vraća kao null da se ne bi prikazao prazan okvir ispod menija.
   */
  it('ne prikazuje prazan spisak dana', async () => {
    openWizard();
    await fixture.whenStable();

    expect(component().templateDays('nepostojeci')).toBeNull();
  });

  /**
   * „Prati moj šablon" postoji zbog ličnog šablona. Ugrađeni šablon doslovno je propisivao
   * nedelje iznad MRV-a, pa se uz njega izbor ne nudi.
   */
  it('nudi izbor broja serija samo uz lični šablon', async () => {
    openWizard();
    await fixture.whenStable();

    expect(component().offersAllocationChoice('upper-lower')).toBe(false);
    expect(component().offersAllocationChoice('custom:abc')).toBe(true);
  });

  it('polje „Broj serija" prikazuje samo uz lični šablon', async () => {
    openWizard();
    await fixture.whenStable();
    fixture.detectChanges();

    const field = () => fixture.nativeElement.querySelector('#block-sets-0');
    expect(field()).toBeNull();

    component().setBlockTemplate(0, 'custom:abc');
    fixture.detectChanges();
    expect(field()).not.toBeNull();
  });

  it('prelaz na ugrađeni šablon vraća balansiranje', async () => {
    openWizard();
    await fixture.whenStable();

    component().setBlockTemplate(0, 'custom:abc');
    component().setBlockAllocation(0, '1');
    expect(component().blocks()[0].setAllocation).toBe(1);

    component().setBlockTemplate(0, 'upper-lower');
    expect(component().blocks()[0].setAllocation).toBe(0);
  });

  /**
   * Predlog modela je isti za oba cilja, pa promena cilja ne sme da poništi model koji je
   * korisnik izabrao; dok je predlog zavisio od cilja, promena cilja ga je menjala.
   */
  it('zadržava izabran model kad se promeni cilj bloka', async () => {
    openWizard();
    await fixture.whenStable();

    component().setBlockModel(0, '3');
    component().setBlockGoal(0, '0');

    expect(component().blocks()[0]).toEqual(
      expect.objectContaining({ goal: 0, periodizationModel: 3 }),
    );
  });

  /**
   * Model se bira tako da ga predlog po cilju ne bi dao: novi blok je blok snage, a dok je
   * predlog zavisio od cilja, blok snage je dobijao obrnut model (2).
   */
  it('novi blok nasleđuje model prethodnog', async () => {
    openWizard();
    await fixture.whenStable();

    component().setBlockModel(0, '0');
    component().addBlock();

    expect(component().blocks().map((block: any) => block.periodizationModel)).toEqual([0, 0]);
  });

  /**
   * Održavanje je uvek ravno (Periodization.ModelFor na serveru), pa ekran ne nudi izbor
   * rasporeda i odmah pokazuje model koji će blok zaista dobiti, umesto da izabrani model
   * pokaže a server ga tiho zameni.
   */
  it('blok održavanja je ravan i nema izbor rasporeda', async () => {
    openWizard();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('#block-model-0')).not.toBeNull();

    component().setBlockModel(0, '3');
    component().setBlockGoal(0, '2');
    fixture.detectChanges();

    expect(component().blocks()[0]).toEqual(
      expect.objectContaining({ goal: 2, periodizationModel: 0 }),
    );
    expect(fixture.nativeElement.querySelector('#block-model-0')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Održavanje je uvek ravno');
    expect(fixture.nativeElement.textContent).toContain('težina se ne podiže kad stigneš do vrha opsega');
    expect(fixture.nativeElement.textContent).toContain('Ravan · 4 ned.');
  });

  it('izbor rasporeda se vraća kad se cilj promeni nazad na rastući', async () => {
    openWizard();
    await fixture.whenStable();

    component().setBlockGoal(0, '2');
    component().setBlockGoal(0, '1');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('#block-model-0')).not.toBeNull();
    expect(fixture.nativeElement.textContent).not.toContain('težina se ne podiže kad stigneš');
  });

  /** Plan održavanja ponavlja isti blok, kao MacrocyclePlanner.AlternatingGoals na serveru. */
  it('novi blok iza održavanja je održavanje i ravan je', async () => {
    openWizard();
    await fixture.whenStable();

    component().setBlockGoal(0, '2');
    component().addBlock();

    expect(
      component().blocks().map((block: any) => [block.goal, block.periodizationModel]),
    ).toEqual([
      [2, 0],
      [2, 0],
    ]);
  });
});

/**
 * Blok koji je generisan i blok koji čeka red nisu ista stvar: prvi ima svoj mezociklus,
 * drugi tek šablon iz kog će nastati. Pregled mora da povuče različit izvor za svaki, jer
 * bi inače za blok na čekanju prikazao serije i opterećenja koja još nisu izračunata.
 */
describe('PlanHome - pregled bloka', () => {
  let fixture: ComponentFixture<PlanHome>;
  let http: HttpTestingController;

  const generated = {
    id: 'block-1',
    order: 1,
    goal: 1,
    templateKey: 'upper-lower',
    templateName: 'Upper/Lower',
    periodizationModel: 0,
    durationWeeks: 4,
    status: 'active',
    mesocycleId: 'meso-1',
    completedSessions: 0,
    totalSessions: 16,
  };

  const pending = {
    ...generated,
    id: 'block-2',
    order: 2,
    status: 'planned',
    mesocycleId: null,
    totalSessions: 0,
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [PlanHome],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PlanHome);

    http.expectOne((request) => request.url.endsWith('/macrocycles/active')).flush({
      id: 'plan-1',
      name: 'Zima 2026',
      startDate: '2026-01-05',
      isActive: true,
      blocks: [generated, pending],
    });

    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  function component(): any {
    return fixture.componentInstance as any;
  }

  it('za generisan blok učitava njegov mezociklus i uzima prvu nedelju', async () => {
    component().toggleBlock(generated);

    const request = http.expectOne((item) => item.url.endsWith('/mesocycles/meso-1'));
    expect(request.request.method).toBe('GET');

    // Nedelje namerno stižu van redosleda: pregled mora da pokaže prvu, ne prvu u nizu.
    request.flush({
      id: 'meso-1',
      weeks: [
        { id: 'w2', weekNumber: 2, sessions: [] },
        { id: 'w1', weekNumber: 1, sessions: [{ id: 's1', dayLabel: 'Upper', exercisePlans: [] }] },
      ],
    });
    await fixture.whenStable();

    expect(component().previewWeek().weekNumber).toBe(1);
  });

  it('za blok na čekanju ne traži mezociklus nego šablon', async () => {
    component().toggleBlock(pending);

    // Mezociklus ne postoji; traženje bi vratilo 404.
    http.expectNone((item) => item.url.includes('/mesocycles/'));
    http.expectOne((item) => item.url.endsWith('/templates')).flush([
      {
        key: 'upper-lower',
        name: 'Upper/Lower',
        isCustom: false,
        note: null,
        days: [{ name: 'Upper', exercises: ['Bench Press'] }],
      },
    ]);
    await fixture.whenStable();

    expect(component().previewWeek()).toBeNull();
    expect(component().templateDays('upper-lower')).not.toBeNull();
  });

  it('drugi klik zatvara pregled', async () => {
    component().toggleBlock(generated);
    http.expectOne((item) => item.url.endsWith('/mesocycles/meso-1')).flush({
      id: 'meso-1',
      weeks: [{ id: 'w1', weekNumber: 1, sessions: [] }],
    });
    await fixture.whenStable();
    expect(component().expandedBlockId()).toBe('block-1');

    component().toggleBlock(generated);
    expect(component().expandedBlockId()).toBeNull();
  });
});

/** Izveštaj o testiranju: posle poslednjeg treninga nema sledećeg koraka. */
describe('PlanHome - završen plan', () => {
  let http: HttpTestingController;

  const block = (order: number, status: string) => ({
    id: `block-${order}`, order, goal: 1, templateKey: 'upper-lower', templateName: 'Upper/Lower',
    periodizationModel: 0, durationWeeks: 4, status, mesocycleId: `meso-${order}`, completedSessions: 16, totalSessions: 16,
  });

  async function open(blocks: object[], novi: boolean): Promise<ComponentFixture<PlanHome>> {
    TestBed.configureTestingModule({
      imports: [PlanHome],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap(novi ? { novi: '1' } : {}) } },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PlanHome);
    http.expectOne((request) => request.url.endsWith('/macrocycles/active')).flush({
      id: 'plan-1', name: 'Zima', startDate: '2026-01-05', isActive: true, blocks,
    });
    fixture.detectChanges();
    await fixture.whenStable();
    return fixture;
  }

  function answerWizard(): void {
    http.expectOne((request) => request.url.endsWith('/templates')).flush([
      { key: 'upper-lower', name: 'Upper/Lower', isCustom: false, note: null, days: [] },
    ]);
    http.expectOne((request) => request.url.includes('/macrocycles/suggested')).flush([
      { goal: 1, templateKey: 'upper-lower', periodizationModel: 1, setAllocation: 0 },
    ]);
  }

  afterEach(() => http.verify());

  it('„Napravi sledeći plan" otvara čarobnjak i briše parametar iz adrese', async () => {
    const fixture = await open([block(1, 'completed')], true);
    answerWizard();
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Naziv plana');
    await fixture.whenStable();
    expect(document.activeElement?.textContent).toBe('Novi plan');
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith([], expect.objectContaining({ queryParams: {}, replaceUrl: true }));
  });

  it('bez parametra čarobnjak ostaje zatvoren', async () => {
    const fixture = await open([block(1, 'completed')], false);

    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Naziv plana');
  });

  for (const [status, asks] of [['completed', false], ['active', true]] as const) {
    it(`${asks ? 'pita' : 'ne pita'} za gašenje starog plana kad je poslednji blok ${status}`, async () => {
      const fixture = await open([block(1, 'completed'), block(2, status)], true);
      answerWizard();
      const screen = fixture.componentInstance as any;
      screen.setPlanName('Proleće');
      screen.submit();

      expect(screen.confirmingTakeover()).toBe(asks);
      const sent = http.match((request) => request.method === 'POST');
      expect(sent.length).toBe(asks ? 0 : 1);
    });
  }

  it('pregled završenog bloka nosi njegov rezime, a aktivnog ne', async () => {
    const fixture = await open([block(1, 'completed'), block(2, 'active')], false);
    const isSummary = (request: { url: string }) => request.url.endsWith('/block-summary');
    const toggle = (index: number) => {
      (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('.tblock__toggle')[index].click();
      fixture.detectChanges();
      http.expectOne((request) => request.url.includes('/mesocycles/')).flush({ id: 'm', weeks: [] });
    };

    toggle(0);
    expect(http.expectOne(isSummary).request.params.get('mesocycleId')).toBe('meso-1');
    toggle(1);
    http.expectNone(isSummary);
  });
});
