import { Component, ElementRef, computed, effect, inject, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { MacrocycleService } from '../../core/api/macrocycle.service';
import { MesocycleService } from '../../core/api/mesocycle.service';
import { OneRepMaxService } from '../../core/api/one-rep-max.service';
import { extractErrorMessage } from '../../core/api/http-error';
import { fixesTheModel, goalAfter, goalLabel, modelFor } from '../../core/models/goal';
import {
  Goal,
  CreateMacrocycleBlockDto,
  MacrocycleBlockDto,
  PeriodizationModel,
  SetAllocation,
  TrainingWeekDto,
  WorkoutTemplateDto,
} from '../../core/models/training.models';
import { BlockSummary } from '../../shared/components/block-summary/block-summary';
import { EmptyState } from '../../shared/components/empty-state/empty-state';
import { prescriptionLabel } from '../../shared/amount-label';
import { Loading } from '../../shared/components/loading/loading';
import { templateDaysFor } from './template-days';
import { calendarDateLabel, calendarDay, dayLabel } from '../../shared/day-label';
import { workoutDayName } from '../../shared/domain-labels';
import { exercisesWithoutMax } from '../../shared/exercises-without-max';
import { localIsoDate, planStartProblem } from '../../shared/local-date';
import { plural } from '../../shared/plural';

/**
 * Rezerva ako spisak šablona ne stigne: čarobnjak mora da ponudi bar nešto, a
 * `upper-lower` je i podrazumevani izbor za predlog blokova.
 */
const FALLBACK_TEMPLATE_KEY = 'upper-lower';

/**
 * Rezervni predlog modela, samo ako predlog sa servera ne stigne. Pravi predlog živi u domenu
 * (Periodization.SuggestedModel) i isti je za svaki cilj i nivo.
 */
const FALLBACK_MODEL = PeriodizationModel.LinearRising;

const MIN_BLOCKS = 1;
const MAX_BLOCKS = 6;

@Component({
  selector: 'app-plan-home',
  imports: [MatIconModule, BlockSummary, EmptyState, Loading],
  templateUrl: './plan-home.html',
  styleUrl: './plan-home.scss',
})
export class PlanHome {
  /** Propis jedne serije: `8–12`, samo `5` kad je propisan tačan broj, ili `30–60 s` kad je vežba na vreme. */
  protected readonly prescription = prescriptionLabel;
  protected readonly calendarDateLabel = calendarDateLabel;
  protected readonly workoutDayName = workoutDayName;

  private readonly macrocycleService = inject(MacrocycleService);
  private readonly mesocycleService = inject(MesocycleService);
  private readonly oneRepMaxService = inject(OneRepMaxService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly wizardTitle = viewChild<ElementRef<HTMLElement>>('wizardTitle');
  private readonly createdTitle = viewChild<ElementRef<HTMLElement>>('createdTitle');
  /** Čarobnjak je otvoren i čeka da se nacrta, pa da fokus ode na njega; dugme koje ga je otvorilo je nestalo. */
  private focusWizard = false;
  /** Čarobnjak je zatražen iz adrese i čeka da se učita plan; `template` je šablon od kog se polazi. */
  private wizardRequest: { template: string | null } | null = null;
  private loadingTemplates?: Subscription;
  private seeding?: Subscription;
  /** Šablon od kog je čarobnjak krenuo. Za svoj broj dana ima prednost, da se povratkom na taj broj ne izgubi. */
  private startTemplate: string | null = null;
  /** Izbor „Prati moj šablon“ po blokovima u trenutku kad je taj šablon napušten; ugrađeni šablon ga briše. */
  private startAllocations: (SetAllocation | undefined)[] = [];

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly notFound = signal(false);

  protected readonly plan = this.macrocycleService.active;

  protected readonly templates = signal<WorkoutTemplateDto[]>([]);

  // Lični šabloni se u padajućem meniju odvajaju u svoju grupu: kad ih ima, korisnik ih
  // traži po imenu koje je sam dao, a ne među sedam ugrađenih.
  protected readonly customTemplates = computed(() =>
    this.templates().filter((template) => template.isCustom),
  );

  protected readonly builtInTemplates = computed(() =>
    this.templates().filter((template) => !template.isCustom),
  );

  protected readonly goalOptions = [
    { value: Goal.Hypertrophy, label: 'Hipertrofija' },
    { value: Goal.Strength, label: 'Snaga' },
    { value: Goal.Maintenance, label: 'Održavanje' },
  ];

  /**
   * Raspored nedelja, sa objasnjenjem sta radi unetim brojevima.
   *
   * Objasnjenje nije ukras. Tvoj opseg ponavljanja nije propis za prvu nedelju nego
   * sidro, a nedelje su pomaci od njega: kod linearnog sidro pada na trecu nedelju, prve
   * dve nose isti opseg uz rezervu vise (prva i seriju manje), poslednje dve seriju vise,
   * manje ponavljanja i rezervu manje. To je definicija
   * periodizacije, ali nigde nije pisalo — pa je prijavljeno kao greska: "uneo sam 8-12,
   * a prva nedelja kaze 11-12".
   */
  protected readonly modelOptions = [
    {
      value: PeriodizationModel.Flat,
      label: 'Ravan',
      weeks: 4,
      effect: 'Tvoj opseg ponavljanja svake nedelje. Četvrta je deload, a početnik je trenira kao ostale.',
    },
    {
      value: PeriodizationModel.LinearRising,
      label: 'Linearan',
      weeks: 6,
      effect:
        'Serije rastu kroz blok, a ponavljanja i rezerva padaju: najteže su dve nedelje pred deload. Prve dve nedelje nose tvoj opseg sa rezervom više, a od 4. ponavljanja padaju.',
    },
    {
      value: PeriodizationModel.Inverse,
      label: 'Obrnut',
      weeks: 6,
      effect:
        'Kreće sa manje ponavljanja nego što si uneo, pa raste ka volumenu. Tvoj opseg dolazi u 3. nedelji.',
    },
  ];

  /**
   * Modeli koje čarobnjak više ne nudi, ali ih nose ranije napravljeni blokovi - da bi plan
   * i dalje pokazao šta blok radi.
   */
  private readonly legacyModelOptions = [
    {
      value: PeriodizationModel.Linear,
      label: 'Linearan (stari)',
      weeks: 6,
      effect: 'Više serija i ponavljanja na početku, teže i manje serija pred kraj.',
    },
  ];

  private modelOption(model: PeriodizationModel) {
    return [...this.modelOptions, ...this.legacyModelOptions].find((option) => option.value === model);
  }

  /**
   * Ko odlucuje o broju serija.
   *
   * Ugradjeni sabloni nose raspored vezbi a ne nameru o volumenu, pa se uvek balansiraju po ciljnom
   * volumenu. Kod licnog sablona je obrnuto: otkucano "3 serije" je namera, pa se uz njega prvo predlaze
   * pracenje sablona (`suggestedAllocation`, na serveru `SetAllocationRule.SuggestedFor`).
   *
   * Zato se izbor nudi samo uz licni sablon (`offersAllocationChoice`). Ugradjeni sablon
   * doslovno je propisivao nedelje iznad MRV-a na svakom nivou, a tekst je govorio samo da
   * volumen "moze ostati ispod cilja". Server isto pravilo primenjuje i sam
   * (`SetAllocationRule`), pa ovaj meni nije jedina brana.
   */
  protected readonly allocationOptions = [
    {
      value: SetAllocation.FollowTemplate,
      label: 'Prati moj šablon',
      effect:
        'Serije polaze od tvog šablona i menjaju se samo po izabranom rasporedu. Sistem ih ne prilagođava cilju, pa nedelja može ostati ispod cilja ili preći granicu oporavka (MRV).',
    },
    {
      value: SetAllocation.TargetVolume,
      label: 'Prilagodi ciljnom volumenu',
      effect: 'Broj serija se podešava tako da nedelja pogodi ciljni volumen po mišiću.',
    },
  ];

  // --- wizard ------------------------------------------------------------------

  protected readonly creating = signal(false);
  protected readonly showWizard = signal(false);

  /**
   * Potvrda pre nego što nov plan ugasi tekući.
   *
   * Prvobitna zamisao je bila da se tekući mezociklus završi ili
   * obriše. Aplikacija je odlučila drugačije — prethodni plan se gasi, ne briše — i to je
   * namerno, ali je do sada bilo **nevidljivo**: dugme „Napravi plan" je bez reči gasilo
   * plan koji je vežbač pratio. Razlika je sada u pitanju, a ne u prećutanoj posledici.
   */
  protected readonly confirmingTakeover = signal(false);
  protected readonly createError = signal<string | null>(null);

  protected readonly deleting = signal(false);
  protected readonly confirmingDelete = signal(false);
  protected readonly deleteError = signal<string | null>(null);

  // --- pregled bloka ---------------------------------------------------------------

  protected readonly expandedBlockId = signal<string | null>(null);
  protected readonly previewLoading = signal(false);
  protected readonly previewError = signal<string | null>(null);

  /**
   * Prva nedelja otvorenog bloka. Drži se jedan blok otvoren, pa je jedno mesto dovoljno -
   * keš po bloku bi rastao bez potrebe, a plan ima najviše šest blokova.
   */
  protected readonly previewWeek = signal<TrainingWeekDto | null>(null);

  /** Naziv koji je vežbač otkucao; dok ga nema, važi predlog iz šablona. */
  private readonly typedName = signal<string | null>(null);
  protected readonly planName = computed(() => this.typedName() ?? this.suggestedName());
  // Lokalni dan, ne UTC: posle ponoći se inače nudio jučerašnji (G10).
  protected readonly startDate = signal(localIsoDate());
  protected readonly blocks = signal<CreateMacrocycleBlockDto[]>([]);

  protected readonly canAddBlock = computed(() => this.blocks().length < MAX_BLOCKS);
  protected readonly canRemoveBlock = computed(() => this.blocks().length > MIN_BLOCKS);
  private readonly suggestedName = computed(
    () => this.templates().find((template) => template.key === this.blocks()[0]?.templateKey)?.name ?? '',
  );

  /** Koliko dana nedeljno se može izabrati: samo ono za šta postoji šablon. */
  protected readonly dayOptions = computed(() =>
    [...new Set(this.templates().map((template) => template.days.length))]
      .filter((days) => days > 0)
      .sort((left, right) => left - right),
  );

  /** Odgovor se čita iz blokova, pa prati i šablon izabran u bloku. Blokovi sa različitim brojem dana ga nemaju. */
  protected readonly daysPerWeek = computed(() => {
    const days = new Set(this.blocks().map((block) => this.daysOf(block.templateKey)));
    return days.size === 1 ? [...days][0] : null;
  });

  /** Izabran broj dana čiji predlog još nije stigao; bez ovoga dodir na sporoj vezi izgleda kao da ne radi ništa. */
  private readonly pendingDays = signal<number | null>(null);
  protected readonly selectedDays = computed(() =>
    this.blocks().length > 0 ? this.daysPerWeek() : this.pendingDays(),
  );

  /** Šta je do sada odlučeno; čitač ekrana ovo izgovara kad se promeni. */
  protected readonly templateHint = computed(() => {
    const blocks = this.blocks();
    if (blocks.length > 0) {
      const key = blocks[0].templateKey;
      const name = this.templates().find((template) => template.key === key)?.name;
      return name && blocks.every((block) => block.templateKey === key)
        ? `Šablon treninga: ${name}. Drugi možeš da izabereš u svakom bloku.`
        : 'Blokovi imaju različite šablone treninga.';
    }

    if (this.pendingDays() !== null) {
      return 'Učitavam predlog…';
    }

    return this.dayOptions().length > 0 ? 'Prema tome se predlaže šablon treninga.' : 'Učitavam šablone…';
  });

  // --- plan je upravo napravljen ----------------------------------------------------

  protected readonly created = signal(false);
  /** Prvi trening novog plana; bez njega (čitanje nije uspelo) dugme vodi na ekran Trening. */
  protected readonly firstSession = signal<{ id: string; label: string } | null>(null);
  protected readonly withoutMax = signal(0);

  /** Šta ne valja sa datumom početka, pre slanja (G5). */
  protected readonly startDateProblem = computed(() => planStartProblem(this.startDate()));

  protected readonly canSubmit = computed(
    () =>
      this.blocks().length > 0 &&
      this.planName().trim().length > 0 &&
      this.startDateProblem() === null &&
      !this.creating(),
  );

  /** Ukupno trajanje plana. Blok traje 4 ili 6 nedelja, zavisno od modela. */
  protected readonly totalWeeks = computed(() =>
    this.blocks().reduce((weeks, block) => weeks + this.modelWeeks(block.periodizationModel), 0),
  );

  /** Svi blokovi su odrađeni: nov plan ne prekida ništa, pa se za gašenje starog ne pita. */
  protected readonly planFinished = computed(() => {
    const blocks = this.plan()?.blocks ?? [];
    return blocks.length > 0 && blocks.every((block) => block.status === 'completed');
  });

  constructor() {
    this.readWizardRequest();
    this.load();

    // Forma stoji ispod završenog plana: bez fokusa bi dodir na „Napravi sledeći plan" pokazao stari plan.
    effect(() => {
      const title = this.wizardTitle();
      if (title && this.focusWizard) {
        this.focusWizard = false;
        title.nativeElement.focus();
      }
    });

    // Forma sa dugmetom „Napravi plan" upravo je nestala, pa fokus prelazi na ono što je zamenilo.
    effect(() => this.createdTitle()?.nativeElement.focus());
  }

  /**
   * „Napravi sledeći plan" sa završenog bloka i „Napravi plan" sa šablona dolaze pravo u čarobnjak. Parametri se
   * odmah brišu iz adrese, da osvežavanje strane ili povratak na nju ne otvore čarobnjak ponovo.
   */
  private readWizardRequest(): void {
    const params = this.route.snapshot.queryParamMap;
    if (!params.has('novi')) {
      return;
    }

    this.wizardRequest = { template: params.get('sablon') };
    void this.router.navigate([], { relativeTo: this.route, queryParams: {}, replaceUrl: true });
  }

  /** Tek kad je plan učitan: iz njega čarobnjak zna koji šablon vežbač već koristi. */
  private openRequestedWizard(): void {
    const request = this.wizardRequest;
    if (request) {
      this.wizardRequest = null;
      this.openWizard(request.template);
    }
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.notFound.set(false);

    this.macrocycleService.loadActive().subscribe({
      next: () => {
        this.loading.set(false);
        this.openRequestedWizard();
      },
      error: (err: unknown) => {
        this.loading.set(false);

        // 404 nije greška: korisnik jednostavno još nema plan. Keš mora da se isprazni,
        // inače bi na ekranu ostao stari plan a prazno stanje se ne bi ni prikazalo.
        if (err instanceof HttpErrorResponse && err.status === 404) {
          this.macrocycleService.reset();
          this.notFound.set(true);
          this.openRequestedWizard();
          return;
        }

        this.error.set(extractErrorMessage(err, 'Ne mogu da učitam plan. Pokušaj ponovo.'));
      },
    });
  }

  // --- wizard actions -----------------------------------------------------------

  /**
   * Prvo pitanje je koliko dana nedeljno, jer od njega zavisi šablon. Preskače se kad je odgovor poznat: vežbač je
   * došao sa svog šablona, ili već ima plan, pa se nudi šablon iz njegovog poslednjeg bloka.
   */
  protected openWizard(templateKey: string | null = null): void {
    this.cancelWizardRequests();
    // Spisak iz ranijeg otvaranja je odmah na ekranu, pa na dane može da se odgovori pre novog odgovora servera.
    this.startTemplate = this.knownTemplate(templateKey);
    this.startAllocations = [];
    this.created.set(false);
    // Potvrda i greška govore o starom planu; posle pravljenja bi stajale uz nov, a potvrda bi obrisala njega.
    this.confirmingDelete.set(false);
    this.deleteError.set(null);
    this.focusWizard = true;
    this.showWizard.set(true);
    this.createError.set(null);
    this.typedName.set(null);
    this.startDate.set(localIsoDate());
    this.blocks.set([]);

    this.loadingTemplates = this.mesocycleService.templates().subscribe({
      next: (templates) => {
        this.templates.set(templates);
        this.seedFromKnown(templateKey);
      },
      error: () => {
        // Spisak iz ranijeg otvaranja je dovoljan. Rezervni nema dane, pa se pitanje bez njega ne može postaviti.
        if (this.dayOptions().length > 0) {
          this.seedFromKnown(templateKey);
          return;
        }

        // Prazan padajući spisak bi zaključao izbor šablona; jedna stavka je dovoljna
        // da čarobnjak ostane upotrebljiv.
        this.templates.set([
          { key: FALLBACK_TEMPLATE_KEY, name: 'Upper/Lower', isCustom: false, note: null, days: [] },
        ]);
        this.seedBlocks(FALLBACK_TEMPLATE_KEY);
      },
    });
  }

  private knownTemplate(templateKey: string | null): string | null {
    return (
      [templateKey, this.plan()?.blocks.at(-1)?.templateKey].find((key) =>
        this.templates().some((template) => template.key === key),
      ) ?? null
    );
  }

  private seedFromKnown(templateKey: string | null): void {
    const known = this.knownTemplate(templateKey);
    this.startTemplate = known;
    // Spisak iz ranijeg otvaranja je možda već bio na ekranu, pa je vežbač stigao da odgovori: njegov odgovor važi.
    if (known && !this.seeding) {
      this.seedBlocks(known);
    }
  }

  /**
   * Početni raspored blokova dolazi sa servera: smenjivanje ciljeva je trenažno pravilo i
   * živi u domenu, pa ga ekran ne izvodi ponovo za sebe.
   */
  private seedBlocks(key: string): void {
    // Drugi odgovor pre nego što stigne predlog za prvi: važi samo poslednji.
    this.seeding?.unsubscribe();
    this.pendingDays.set(this.daysOf(key));
    this.seeding = this.macrocycleService.suggestedBlocks(2, Goal.Hypertrophy, key).subscribe({
      next: (blocks) => this.blocks.set(blocks),
      error: () =>
        this.blocks.set([
          {
            goal: Goal.Hypertrophy,
            templateKey: key,
            periodizationModel: FALLBACK_MODEL,
            setAllocation: this.suggestedAllocation(key, Goal.Hypertrophy),
          },
          {
            goal: Goal.Strength,
            templateKey: key,
            periodizationModel: FALLBACK_MODEL,
            setAllocation: this.suggestedAllocation(key, Goal.Strength),
          },
        ]),
    });
  }

  private daysOf(templateKey: string): number | null {
    return this.templates().find((template) => template.key === templateKey)?.days.length ?? null;
  }

  /**
   * Predlaže prvi ugrađen šablon sa toliko dana. Redosled u katalogu zato nije slučajan i drži ga test
   * (`TheFirstTemplateOfEachFrequency_IsTheOneTheWizardSuggests`). Prednost ima samo šablon od kog se krenulo, a
   * ostali lični se predlažu tek kad ugrađenog nema.
   */
  protected chooseDays(days: number): void {
    const start = this.templates().filter((candidate) => candidate.key === this.startTemplate);
    const template = [...start, ...this.builtInTemplates(), ...this.customTemplates()].find(
      (candidate) => candidate.days.length === days,
    );
    if (!template) {
      return;
    }

    if (this.blocks().length === 0) {
      this.seedBlocks(template.key);
      return;
    }

    // Izbor se pamti kad blok napušta šablon od kog se krenulo, i vraća samo bloku koji ga je napustio.
    const returns = this.blocks().map((block) => block.templateKey !== this.startTemplate);
    this.startAllocations = this.blocks().map((block, index) =>
      returns[index] ? this.startAllocations[index] : block.setAllocation,
    );

    this.blocks().forEach((_, index) => this.setBlockTemplate(index, template.key));

    if (template.key === this.startTemplate) {
      this.blocks.update((blocks) =>
        blocks.map((block, index) => ({
          ...block,
          setAllocation: (returns[index] ? this.startAllocations[index] : undefined) ?? block.setAllocation,
        })),
      );
    }
  }

  /** Odgovor na zahtev iz ranijeg otvaranja ne sme da popuni novo. */
  private cancelWizardRequests(): void {
    this.loadingTemplates?.unsubscribe();
    this.seeding?.unsubscribe();
    this.seeding = undefined;
    this.pendingDays.set(null);
  }

  protected closeWizard(): void {
    this.cancelWizardRequests();
    this.showWizard.set(false);
    this.confirmingTakeover.set(false);
  }

  protected setPlanName(value: string): void {
    this.typedName.set(value);
  }

  protected setStartDate(value: string): void {
    this.startDate.set(value);
  }

  protected addBlock(): void {
    if (!this.canAddBlock()) {
      return;
    }

    // Novi blok podrazumevano smenjuje cilj prethodnog (održavanje ga ponavlja) i nasleđuje njegov šablon i
    // model; iza bloka održavanja koji je ravan novi blok je održavanje, pa model ne treba ponovo nametati.
    this.blocks.update((blocks) => {
      const last = blocks[blocks.length - 1];
      const goal = goalAfter(last.goal);

      return [
        ...blocks,
        {
          goal,
          templateKey: last.templateKey,
          periodizationModel: last.periodizationModel,
          setAllocation: last.setAllocation,
        },
      ];
    });
  }

  protected removeBlock(index: number): void {
    if (!this.canRemoveBlock()) {
      return;
    }

    this.blocks.update((blocks) => blocks.filter((_, i) => i !== index));
  }

  protected setBlockGoal(index: number, raw: string): void {
    const goal = Number(raw) as Goal;
    // Model ne prati cilj: predlog je isti za hipertrofiju i snagu, pa bi promena cilja samo
    // poništila model koji je korisnik možda već izabrao. Izuzetak je održavanje, koje je uvek
    // ravno, pa ekran odmah pokazuje model koji će blok zaista dobiti.
    //
    // Broj serija prati cilj samo dok stoji na predlogu: održavanje se na MEV spušta balansiranjem, a ostali ciljevi
    // uz lični šablon prate otkucane serije. Izbor koji je korisnik sam napravio ostaje.
    this.blocks.update((blocks) =>
      blocks.map((block, i) =>
        i === index
          ? {
              ...block,
              goal,
              periodizationModel: modelFor(goal, block.periodizationModel),
              setAllocation:
                block.setAllocation === this.suggestedAllocation(block.templateKey, block.goal)
                  ? this.suggestedAllocation(block.templateKey, goal)
                  : block.setAllocation,
            }
          : block,
      ),
    );
  }

  protected setBlockTemplate(index: number, templateKey: string): void {
    // Izbor ostaje samo između dva lična šablona. Prelaz na ugrađeni vraća balansiranje, jer izbor koji meni više ne
    // prikazuje ne sme da ostane upisan u blok, a prelaz sa ugrađenog na lični počinje od predloga za lični.
    this.blocks.update((blocks) =>
      blocks.map((block, i) =>
        i === index
          ? {
              ...block,
              templateKey,
              setAllocation:
                this.offersAllocationChoice(templateKey) && this.offersAllocationChoice(block.templateKey)
                  ? block.setAllocation
                  : this.suggestedAllocation(templateKey, block.goal),
            }
          : block,
      ),
    );
  }

  /** „Prati moj šablon" postoji samo uz lični šablon; vidi `allocationOptions`. */
  protected offersAllocationChoice(templateKey: string): boolean {
    return this.templates().some((template) => template.key === templateKey && template.isCustom);
  }

  /**
   * Od čega blok polazi: otkucane serije ličnog šablona su namera, a ugrađeni šablon je nema. Održavanje se na
   * minimalni volumen spušta samo balansiranjem. Isto pravilo kao `SetAllocationRule.SuggestedFor`.
   */
  private suggestedAllocation(templateKey: string, goal: Goal): SetAllocation {
    return this.offersAllocationChoice(templateKey) && goal !== Goal.Maintenance
      ? SetAllocation.FollowTemplate
      : SetAllocation.TargetVolume;
  }

  protected setBlockModel(index: number, raw: string): void {
    const periodizationModel = Number(raw) as PeriodizationModel;
    this.blocks.update((blocks) =>
      blocks.map((block, i) => (i === index ? { ...block, periodizationModel } : block)),
    );
  }

  /** Koliko nedelja nosi blok sa datim modelom. */
  protected setBlockAllocation(index: number, raw: string): void {
    const setAllocation = Number(raw) as SetAllocation;
    this.blocks.update((blocks) =>
      blocks.map((block, i) => (i === index ? { ...block, setAllocation } : block)),
    );
  }

  protected modelEffect(model: PeriodizationModel): string {
    return this.modelOption(model)?.effect ?? '';
  }

  protected allocationEffect(allocation: SetAllocation): string {
    return this.allocationOptions.find((option) => option.value === allocation)?.effect ?? '';
  }

  protected modelWeeks(model: PeriodizationModel): number {
    return this.modelOption(model)?.weeks ?? 4;
  }

  protected modelLabel(model: PeriodizationModel): string {
    return this.modelOption(model)?.label ?? 'Ravan';
  }

  /**
   * „Napravi plan" pita kada bi nov plan prekinuo tekući, a pravi odmah kada plana nema ili je ceo odrađen.
   */
  protected submit(): void {
    if (!this.canSubmit()) {
      return;
    }

    if (this.plan() && !this.planFinished() && !this.confirmingTakeover()) {
      this.confirmingTakeover.set(true);
      return;
    }

    this.create();
  }

  protected cancelTakeover(): void {
    this.confirmingTakeover.set(false);
  }

  protected create(): void {
    if (!this.canSubmit()) {
      return;
    }

    this.confirmingTakeover.set(false);
    this.creating.set(true);
    this.createError.set(null);

    this.macrocycleService
      .create({
        name: this.planName().trim(),
        startDate: this.startDate(),
        blocks: this.blocks(),
      })
      .subscribe({
        next: () => {
          this.creating.set(false);
          this.showWizard.set(false);
          this.notFound.set(false);
          // Novi plan uvek gasi stari mezociklus i pravi novi, pa keširani trening
          // više ne važi.
          this.mesocycleService.reset();
          this.showCreated();
        },
        error: (err: unknown) => {
          this.creating.set(false);
          this.createError.set(
            extractErrorMessage(err, 'Plan nije napravljen. Proveri podatke i pokušaj ponovo.'),
          );
        },
      });
  }

  /** Posle pravljenja: prvi trening i koliko vežbi čeka maksimum. Neuspelo čitanje samo skraćuje poruku. */
  private showCreated(): void {
    this.firstSession.set(null);
    this.withoutMax.set(0);
    this.created.set(true);

    this.mesocycleService.loadActive().subscribe({
      next: (mesocycle) => {
        const first = [...mesocycle.weeks]
          .sort((left, right) => left.weekNumber - right.weekNumber)
          .flatMap((week) => week.sessions)[0];
        if (first) {
          const day = first.date ? `, ${dayLabel(calendarDay(first.date))}` : '';
          this.firstSession.set({ id: first.id, label: workoutDayName(first.dayLabel) + day });
        }

        this.oneRepMaxService.load().subscribe({
          next: (maxes) => this.withoutMax.set(exercisesWithoutMax(mesocycle, maxes).length),
          error: () => undefined,
        });
      },
      error: () => undefined,
    });
  }

  protected startFirst(): void {
    const first = this.firstSession();
    void this.router.navigateByUrl(first ? `/session/${first.id}` : '/workout');
  }

  protected enterMaxima(): void {
    void this.router.navigate(['/onboarding'], { queryParams: { posle: 'trening' } });
  }

  // --- display helpers ----------------------------------------------------------

  /** Ukupno trajanje postojećeg plana; blokovi mogu biti različite dužine. */
  protected planWeeks(plan: { blocks: MacrocycleBlockDto[] }): number {
    return plan.blocks.reduce((weeks, block) => weeks + block.durationWeeks, 0);
  }

  protected readonly goalLabel = goalLabel;

  /** Blok sa ovim ciljem nema izbor rasporeda: održavanje je uvek ravno. */
  protected readonly fixesTheModel = fixesTheModel;

  /** Raspored koji održavanje dobija; naziv i trajanje se čitaju iz istog spiska kao za ostale. */
  protected readonly flatModel = PeriodizationModel.Flat;

  /** Šta cilj menja u bloku, kad nije očigledno iz imena. */
  protected goalEffect(goal: Goal): string {
    return goal === Goal.Maintenance
      ? 'Oko minimalnog volumena (MEV), težina se ne podiže kad stigneš do vrha opsega i granice se iz ovog bloka ne uče. Plan od više blokova održavanja ponavlja isti blok.'
      : '';
  }

  /**
   * Upozorenje izabranog šablona. Padajući spisak prikazuje samo naziv, pa bi se bez ovoga
   * dugoročan plan mogao sastaviti od šablona čije ograničenje korisnik nikad ne vidi.
   */
  protected templateNote(templateKey: string): string | null {
    return this.templates().find((template) => template.key === templateKey)?.note ?? null;
  }

  /** Dani i vežbe izabranog šablona, za cilj bloka (vidi templateDaysFor). */
  protected templateDays(templateKey: string, goal: Goal): WorkoutTemplateDto['days'] | null {
    return templateDaysFor(
      this.templates().find((template) => template.key === templateKey),
      goal,
    );
  }

  protected blockLabel(count: number): string {
    return plural(count, 'blok', 'bloka', 'blokova');
  }

  protected dayCountLabel(count: number): string {
    return plural(count, 'dan', 'dana', 'dana');
  }

  protected exerciseLabel(count: number): string {
    return plural(count, 'vežbu', 'vežbe', 'vežbi');
  }

  protected weekLabel(count: number): string {
    return plural(count, 'nedelja', 'nedelje', 'nedelja');
  }

  protected statusLabel(block: MacrocycleBlockDto): string {
    switch (block.status) {
      case 'completed':
        return 'Završen';
      case 'active':
        return 'U toku';
      default:
        return 'Na čekanju';
    }
  }

  protected progressPct(block: MacrocycleBlockDto): number {
    if (block.totalSessions === 0) {
      return 0;
    }

    return Math.round((block.completedSessions / block.totalSessions) * 100);
  }

  /**
   * Otvara i zatvara pregled bloka.
   *
   * Blok koji je generisan ima svoj mezociklus, pa se pokazuje šta u njemu zaista stoji.
   * Blok koji čeka red ga nema - njegov trening nastaje tek kad mu dođe red, od tadašnjih
   * 1RM vrednosti - pa se pokazuje šablon iz kog će nastati. To su dve različite stvari i
   * ekran ih ne sme prikazati kao istu.
   */
  protected toggleBlock(block: MacrocycleBlockDto): void {
    if (this.expandedBlockId() === block.id) {
      this.expandedBlockId.set(null);
      return;
    }

    this.expandedBlockId.set(block.id);
    this.previewError.set(null);
    this.previewWeek.set(null);

    if (block.mesocycleId) {
      this.loadPreviewWeek(block.mesocycleId);
      return;
    }

    // Spisak šablona treba i pregledu, ne samo čarobnjaku; učitava se jednom.
    if (this.templates().length === 0) {
      this.loadTemplates();
    }
  }

  private loadPreviewWeek(mesocycleId: string): void {
    this.previewLoading.set(true);

    this.mesocycleService.byId(mesocycleId).subscribe({
      next: (mesocycle) => {
        this.previewLoading.set(false);
        this.previewWeek.set(
          [...mesocycle.weeks].sort((left, right) => left.weekNumber - right.weekNumber)[0] ?? null,
        );
      },
      error: (err: unknown) => {
        this.previewLoading.set(false);
        this.previewError.set(
          extractErrorMessage(err, 'Ne mogu da učitam pregled bloka. Pokušaj ponovo.'),
        );
      },
    });
  }

  private loadTemplates(): void {
    this.previewLoading.set(true);

    this.mesocycleService.templates().subscribe({
      next: (templates) => {
        this.previewLoading.set(false);
        this.templates.set(templates);
      },
      error: (err: unknown) => {
        this.previewLoading.set(false);
        this.previewError.set(
          extractErrorMessage(err, 'Ne mogu da učitam šablon bloka. Pokušaj ponovo.'),
        );
      },
    });
  }

  // --- brisanje plana -------------------------------------------------------------

  protected requestDelete(): void {
    this.deleteError.set(null);
    this.confirmingDelete.set(true);
  }

  protected cancelDelete(): void {
    this.confirmingDelete.set(false);
  }

  /**
   * Briše ceo plan, sa mezociklusima svih blokova. Brisanje pojedinačnog mezociklusa više
   * ne postoji: blok bez svog treninga je stanje koje plan sam popravlja tako što ga
   * ponovo generiše, pa je ranije obrisan mezociklus umeo da se vrati.
   */
  protected confirmDelete(): void {
    const current = this.plan();
    if (!current || this.deleting()) {
      return;
    }

    this.deleting.set(true);
    this.deleteError.set(null);

    this.macrocycleService.delete(current.id).subscribe({
      next: () => {
        this.deleting.set(false);
        this.confirmingDelete.set(false);
        this.notFound.set(true);
        this.created.set(false);
        // Trening je nestao zajedno sa planom; keširani mezociklus više ne postoji.
        this.mesocycleService.reset();
      },
      error: (err: unknown) => {
        this.deleting.set(false);
        this.confirmingDelete.set(false);
        this.deleteError.set(
          extractErrorMessage(err, 'Brisanje nije uspelo. Pokušaj ponovo.'),
        );
      },
    });
  }
}
