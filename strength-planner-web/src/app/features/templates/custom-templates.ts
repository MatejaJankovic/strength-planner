import { HttpErrorResponse } from '@angular/common/http';
import { afterNextRender, Component, computed, DestroyRef, ElementRef, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { forkJoin, of, Subscription } from 'rxjs';
import { extractErrorMessage } from '../../core/api/http-error';
import { CustomTemplateService } from '../../core/api/custom-template.service';
import { ExerciseService } from '../../core/api/exercise.service';
import { MesocycleService } from '../../core/api/mesocycle.service';
import { goalLabel } from '../../core/models/goal';
import {
  CustomTemplateDto,
  ExerciseDto,
  Goal,
  SaveCustomTemplateRequest,
  TEMPLATE_LIMITS,
  WorkoutTemplateDto,
} from '../../core/models/training.models';
import { Loading } from '../../shared/components/loading/loading';
import { TIMED, prescriptionLabel } from '../../shared/amount-label';
import { workoutDayName } from '../../shared/domain-labels';
import { commitNumber } from '../../shared/number-field';
import { plural } from '../../shared/plural';

/** Vežba u danu koji se sastavlja. Drži se identifikator, naziv se čita iz kataloga. */
interface DraftExercise {
  exerciseId: string;
  sets: number;
  repRangeMin: number;
  repRangeMax: number;
  /** Trajanje kad je vežba na vreme (ponavljanja su tada 0), inače null. */
  secondsMin: number | null;
  secondsMax: number | null;
}

type RangeField = 'repRangeMin' | 'repRangeMax' | 'secondsMin' | 'secondsMax';

/** Polja opsega jednog reda: ponavljanja ili sekunde, sa granicama koje server prima. */
interface RangeFields {
  label: string;
  from: { field: RangeField; value: number };
  to: { field: RangeField; value: number };
  min: number;
  max: number;
}

interface DraftDay {
  /** Po čemu ekran prepoznaje dan: mesto i naziv se menjaju dok se šablon sastavlja. Ne šalje se serveru. */
  key: number;
  name: string;
  exercises: DraftExercise[];
}

/** Donja granica opsega je iznad gornje; takav šablon se ne čuva. */
function isInverted(exercise: DraftExercise): boolean {
  return exercise.secondsMin !== null && exercise.secondsMax !== null
    ? exercise.secondsMin > exercise.secondsMax
    : exercise.repRangeMin > exercise.repRangeMax;
}

/** Upis je izgubio trku sa drugim zahtevom nad istim šablonom (409). */
function isClash(err: unknown): boolean {
  return err instanceof HttpErrorResponse && err.status === 409;
}

/**
 * Brisanje nije imalo šta da obriše: šablon je uklonio drugi zahtev, u istom trenutku (409) ili
 * ranije, dok je ovaj ekran još prikazivao stari spisak (404).
 */
function isAlreadyGone(err: unknown): boolean {
  return isClash(err) || (err instanceof HttpErrorResponse && err.status === 404);
}

@Component({
  selector: 'app-custom-templates',
  imports: [MatIconModule, Loading],
  templateUrl: './custom-templates.html',
  styleUrl: './custom-templates.scss',
})
export class CustomTemplates {
  /** Propis jedne serije: `8–12`, samo `5` kad je propisan tačan broj, ili `30–60 s` kad je vežba na vreme. */
  protected readonly prescription = prescriptionLabel;
  protected readonly plural = plural;
  protected readonly workoutDayName = workoutDayName;

  private readonly customTemplateService = inject(CustomTemplateService);
  private readonly exerciseService = inject(ExerciseService);
  private readonly mesocycleService = inject(MesocycleService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly limits = TEMPLATE_LIMITS;

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly templates = signal<CustomTemplateDto[]>([]);
  protected readonly exercises = signal<ExerciseDto[]>([]);

  // --- kopija ugrađenog šablona ---------------------------------------------------

  protected readonly builtIn = signal<WorkoutTemplateDto[]>([]);
  protected readonly goals = [Goal.Hypertrophy, Goal.Strength, Goal.Maintenance].map((value) => ({
    value,
    label: goalLabel(value),
  }));
  protected readonly copyKey = signal('');
  /** Upozorenje ugrađenog šablona se vidi pre kopiranja: sačuvana kopija ga ne nosi. */
  protected readonly copyNote = computed(
    () => this.builtIn().find((template) => template.key === this.copyKey())?.note ?? null,
  );
  protected readonly copyGoal = signal<Goal>(Goal.Hypertrophy);
  protected readonly copying = signal(false);
  protected readonly copyError = signal<string | null>(null);
  /** Od čega je otvoren editor krenuo, da se kaže šta u njemu već stoji. */
  protected readonly copiedFrom = signal<string | null>(null);
  private copyRequest?: Subscription;
  private nextDayKey = 0;
  private readonly destroyRef = inject(DestroyRef);

  // --- editor -----------------------------------------------------------------

  /** Otvoren editor: null je zatvoren, prazan string nov šablon, id izmena postojećeg. */
  protected readonly editingId = signal<string | null | undefined>(undefined);
  protected readonly name = signal('');
  protected readonly days = signal<DraftDay[]>([]);
  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly confirmingDeleteId = signal<string | null>(null);

  protected readonly isEditorOpen = computed(() => this.editingId() !== undefined);

  protected readonly canAddDay = computed(() => this.days().length < this.limits.maxDays);

  protected readonly exerciseCount = computed(() =>
    this.days().reduce((total, day) => total + day.exercises.length, 0),
  );

  /**
   * Šablon bez ijedne vežbe ne bi napravio nijedan trening, a server bi ga odbio tek posle
   * poziva. Dugme je zato zaključano dok se to ne ispuni.
   */
  protected readonly canSave = computed(() => {
    const days = this.days();
    const names = days.map((day) => day.name.trim().toLocaleLowerCase('sr'));

    return (
      this.name().trim().length > 0 &&
      days.length > 0 &&
      days.every((day) => day.name.trim().length > 0 && day.exercises.length > 0) &&
      new Set(names).size === names.length &&
      !days.some((day) => day.exercises.some(isInverted))
    );
  });

  /** Poruka uz zaključano dugme, da se ne pogađa šta nedostaje. */
  protected readonly saveBlockedReason = computed(() => {
    const days = this.days();

    if (days.some((day) => day.exercises.some(isInverted))) {
      return 'Kod neke vežbe je „od“ veće od „do“. Ispravi opseg.';
    }

    if (this.name().trim().length === 0) {
      return 'Unesi naziv šablona.';
    }
    if (days.length === 0) {
      return 'Dodaj bar jedan dan.';
    }
    if (days.some((day) => day.name.trim().length === 0)) {
      return 'Svaki dan mora da ima naziv.';
    }
    if (days.some((day) => day.exercises.length === 0)) {
      return 'Svaki dan mora da ima bar jednu vežbu.';
    }

    const names = days.map((day) => day.name.trim().toLocaleLowerCase('sr'));
    if (new Set(names).size !== names.length) {
      return 'Nazivi dana moraju da se razlikuju.';
    }

    return null;
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    forkJoin({
      templates: this.customTemplateService.list(),
      exercises: this.exerciseService.load(),
      // Ugrađeni se ne menjaju dok je ekran otvoren, pa se posle čuvanja ne traže ponovo.
      offered: this.builtIn().length > 0 ? of(this.builtIn()) : this.mesocycleService.templates(),
    }).subscribe({
      next: ({ templates, exercises, offered }) => {
        this.templates.set(templates);
        this.exercises.set(exercises);
        this.builtIn.set(offered.filter((template) => !template.isCustom));
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(
          extractErrorMessage(err, 'Ne mogu da učitam šablone. Proveri vezu i pokušaj ponovo.'),
        );
      },
    });
  }

  /**
   * Osvežava samo spisak, bez ekrana za učitavanje: otvoren editor i uneto ostaju. Neuspeh se
   * ne prijavljuje, jer poruka zbog koje se osvežava već stoji na ekranu.
   */
  private refreshTemplates(): void {
    this.customTemplateService.list().subscribe({
      next: (templates) => this.templates.set(templates),
      error: () => undefined,
    });
  }

  protected exerciseName(exerciseId: string): string {
    return this.exercises().find((exercise) => exercise.id === exerciseId)?.name ?? '';
  }

  // --- otvaranje i zatvaranje editora -------------------------------------------

  /**
   * Otvara editor sa ugrađenim šablonom u njemu. Šablon nastaje tek na „Sačuvaj“, pa „Odustani“ ne ostavlja
   * kopiju koju niko nije tražio.
   */
  protected copyBuiltIn(): void {
    const source = this.builtIn().find((template) => template.key === this.copyKey());
    if (!source || this.copying()) {
      return;
    }

    const goal = this.copyGoal();
    this.copying.set(true);
    this.copyError.set(null);
    // Odgovor posle odlaska sa ekrana nema gde da otvori editor, a fokus bi tada bacio grešku.
    const request = this.customTemplateService.copyBuiltIn(source.key, goal).pipe(takeUntilDestroyed(this.destroyRef));
    this.copyRequest = request.subscribe({
      next: (copy) => {
        this.startNew();
        this.name.set(`${copy.name} (moj)`);
        this.days.set(copy.days.map((day) => ({ ...day, name: workoutDayName(day.name), key: this.nextDayKey++ })));
        this.copiedFrom.set(`${source.name}, ${goalLabel(goal).toLocaleLowerCase('sr')}`);
        // Dugme koje je otvorilo editor više ne postoji.
        this.focus('#editor-title');
      },
      error: (err: unknown) => {
        this.copying.set(false);
        this.copyError.set(extractErrorMessage(err, 'Šablon nije kopiran. Proveri vezu i pokušaj ponovo.'));
      },
    });
  }

  /** Vrednost iz menija je tekst, a cilj je broj. */
  protected setCopyGoal(value: string): void {
    this.copyGoal.set(Number(value) as Goal);
  }

  /** Odgovor na kopiranje koji zakasni ne sme da zameni ono što je u međuvremenu otvoreno. */
  private dropCopy(): void {
    this.copyRequest?.unsubscribe();
    this.copying.set(false);
    this.copyError.set(null);
    this.copiedFrom.set(null);
    this.moved.set('');
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), {
      injector: this.injector,
    });
  }

  protected startNew(): void {
    this.dropCopy();
    this.editingId.set(null);
    this.name.set('');
    this.days.set([this.newDay(1)]);
    this.saveError.set(null);
  }

  protected startEdit(template: CustomTemplateDto): void {
    this.dropCopy();
    this.editingId.set(template.id);
    this.name.set(template.name);
    this.days.set(
      template.days.map((day) => ({
        key: this.nextDayKey++,
        name: workoutDayName(day.name),
        exercises: day.exercises.map((exercise) => ({
          exerciseId: exercise.exerciseId,
          sets: exercise.sets,
          repRangeMin: exercise.repRangeMin,
          repRangeMax: exercise.repRangeMax,
          secondsMin: exercise.secondsMin,
          secondsMax: exercise.secondsMax,
        })),
      })),
    );
    this.saveError.set(null);
  }

  protected closeEditor(): void {
    this.editingId.set(undefined);
    this.saveError.set(null);
  }

  // --- dani --------------------------------------------------------------------

  private newDay(index: number): DraftDay {
    return { key: this.nextDayKey++, name: `Dan ${index}`, exercises: [] };
  }

  /**
   * Naziv novog dana mora da bude slobodan: server odbija dva dana istog naziva, jer naziv
   * postaje oznaka treninga po kojoj deload prepoznaje dan.
   */
  protected addDay(): void {
    if (!this.canAddDay()) {
      return;
    }

    this.days.update((days) => {
      const taken = new Set(days.map((day) => day.name.trim().toLocaleLowerCase('sr')));
      let candidate = days.length + 1;

      while (taken.has(`dan ${candidate}`)) {
        candidate += 1;
      }

      return [...days, this.newDay(candidate)];
    });
  }

  protected removeDay(dayIndex: number): void {
    this.days.update((days) => days.filter((_, index) => index !== dayIndex));
  }

  protected setDayName(dayIndex: number, value: string): void {
    this.days.update((days) =>
      days.map((day, index) => (index === dayIndex ? { ...day, name: value } : day)),
    );
  }

  // --- vežbe u danu -------------------------------------------------------------

  protected canAddExercise(dayIndex: number): boolean {
    return (this.days()[dayIndex]?.exercises.length ?? 0) < this.limits.maxExercisesPerDay;
  }

  /**
   * Vežbe koje dan još nema. Server odbija istu vežbu dvaput u danu - automatski deload
   * izvodi polazni broj serija po paru (dan, vežba) - pa se ovde i ne nudi.
   */
  protected availableFor(dayIndex: number): ExerciseDto[] {
    const taken = new Set(this.days()[dayIndex]?.exercises.map((item) => item.exerciseId) ?? []);

    // Arhivirana se ne nudi, ali vežba koja već stoji u šablonu zadržava svoj naziv.
    return this.exercises().filter((exercise) => !taken.has(exercise.id) && !exercise.isArchived);
  }

  /** Tip vežbe; ona koje nema u katalogu se čita kao složena. */
  private typeOf(exerciseId: string): string {
    return this.exercises().find((exercise) => exercise.id === exerciseId)?.type ?? 'Compound';
  }

  /** Šta red vežbe pita: trajanje u sekundama, ili ponavljanja (izolacija do 20, složena do 12). */
  protected rangeOf(exercise: DraftExercise): RangeFields {
    if (exercise.secondsMin !== null && exercise.secondsMax !== null) {
      return {
        label: 'Trajanje (s)',
        from: { field: 'secondsMin', value: exercise.secondsMin },
        to: { field: 'secondsMax', value: exercise.secondsMax },
        min: this.limits.minSeconds,
        max: this.limits.maxSeconds,
      };
    }

    return {
      label: 'Ponavljanja',
      from: { field: 'repRangeMin', value: exercise.repRangeMin },
      to: { field: 'repRangeMax', value: exercise.repRangeMax },
      min: this.limits.minReps,
      max: this.typeOf(exercise.exerciseId) === 'Isolation' ? this.limits.maxIsolationReps : this.limits.maxReps,
    };
  }

  /** Opseg koji nova vežba dobija, isti kao u ugrađenom šablonu. */
  private startingRange(exerciseId: string): Omit<DraftExercise, 'exerciseId' | 'sets'> {
    const seconds = { secondsMin: null, secondsMax: null };
    switch (this.typeOf(exerciseId)) {
      case TIMED:
        return {
          repRangeMin: 0,
          repRangeMax: 0,
          secondsMin: this.limits.holdMinSeconds,
          secondsMax: this.limits.holdMaxSeconds,
        };
      case 'Isolation':
        return { repRangeMin: this.limits.isolationMinReps, repRangeMax: this.limits.maxIsolationReps, ...seconds };
      default:
        return { repRangeMin: this.limits.compoundMinReps, repRangeMax: this.limits.maxReps, ...seconds };
    }
  }

  /**
   * Nova vežba kreće od opsega koji bi dobila i u ugrađenom šablonu - izolacija 10-20,
   * složena 8-12, na vreme 30-60 s - uz 3 serije; svaka vrednost je odmah izmenjiva.
   */
  protected addExercise(dayIndex: number, exerciseId: string): void {
    if (!exerciseId || !this.canAddExercise(dayIndex)) {
      return;
    }

    this.days.update((days) =>
      days.map((day, index) =>
        index === dayIndex
          ? {
              ...day,
              exercises: [
                ...day.exercises,
                { exerciseId, sets: 3, ...this.startingRange(exerciseId) },
              ],
            }
          : day,
      ),
    );
  }

  protected removeExercise(dayIndex: number, exerciseIndex: number): void {
    this.days.update((days) =>
      days.map((day, index) =>
        index === dayIndex
          ? { ...day, exercises: day.exercises.filter((_, i) => i !== exerciseIndex) }
          : day,
      ),
    );
  }

  /** Poslednje pomeranje, za čitač ekrana: red se menja iznad ili ispod dugmeta, pa se inače ne čuje ništa. */
  protected readonly moved = signal('');

  /** Menja mesta susednim vežbama. Redosled u danu je redosled u treningu. */
  protected moveExercise(dayIndex: number, from: number, step: -1 | 1): void {
    const exercises = this.days()[dayIndex]?.exercises ?? [];
    const to = from + step;
    if (!exercises[from] || !exercises[to]) {
      return;
    }

    const reordered = [...exercises];
    [reordered[from], reordered[to]] = [reordered[to], reordered[from]];
    this.days.update((days) =>
      days.map((day, index) => (index === dayIndex ? { ...day, exercises: reordered } : day)),
    );
    this.moved.set(`${this.exerciseName(exercises[from].exerciseId)}: ${to + 1}. od ${exercises.length}`);

    // Fokus ide za vežbom, da se ista vežba pomera više puta zaredom. Na kraju spiska je to dugme ugašeno.
    const atEnd = to + step < 0 || to + step >= exercises.length;
    const direction = (step < 0) !== atEnd ? 'up' : 'down';
    this.focus(`#move-${direction}-${dayIndex}-${to}`);
  }

  /** Opseg čija je donja granica iznad gornje: šablon se takav ne čuva (vidi `setExerciseNumber`). */
  protected isInverted(exercise: DraftExercise): boolean {
    return isInverted(exercise);
  }

  /**
   * Upisuje broj u vežbu, sveden u granice, i vraća ga u polje iz kog je došao (`commitNumber`).
   *
   * Susedno polje se namerno **ne** pomera. Ranije je „od“ preko „do“ tiho povlačilo drugu granicu:
   * ko otkuca „do“ 8 pa odmah tapne „Sačuvaj“, video je 12–8, a sačuvano je 3×8, jer se polje
   * potvrdi tek u tom tapu (G4). Obrnut opseg sada ostaje kako je otkucan, red to kaže, a čuvanje
   * čeka ispravku.
   */
  protected setExerciseNumber(
    dayIndex: number,
    exerciseIndex: number,
    field: 'sets' | RangeField,
    value: string,
    input?: HTMLInputElement,
  ): void {
    const exercise = this.days()[dayIndex]?.exercises[exerciseIndex];
    if (!exercise) {
      return;
    }

    const bounds =
      field === 'sets'
        ? { min: this.limits.minSets, max: this.limits.maxSets }
        : this.rangeOf(exercise);
    const clamped = commitNumber(
      value,
      exercise[field] ?? bounds.min,
      (typed) => Math.min(Math.max(Math.round(typed), bounds.min), bounds.max),
      input,
    );

    this.days.update((days) =>
      days.map((day, index) => {
        if (index !== dayIndex) {
          return day;
        }

        return {
          ...day,
          exercises: day.exercises.map((exercise, i) => {
            if (i !== exerciseIndex) {
              return exercise;
            }

            return { ...exercise, [field]: clamped };
          }),
        };
      }),
    );
  }

  // --- čuvanje i brisanje --------------------------------------------------------

  protected save(): void {
    if (this.saving() || !this.canSave()) {
      return;
    }

    const request: SaveCustomTemplateRequest = {
      name: this.name().trim(),
      days: this.days().map((day) => ({
        name: day.name.trim(),
        exercises: day.exercises.map((exercise) => ({
          exerciseId: exercise.exerciseId,
          sets: exercise.sets,
          repRangeMin: exercise.repRangeMin,
          repRangeMax: exercise.repRangeMax,
          secondsMin: exercise.secondsMin,
          secondsMax: exercise.secondsMax,
        })),
      })),
    };

    this.saving.set(true);
    this.saveError.set(null);

    const editingId = this.editingId();
    const call = editingId
      ? this.customTemplateService.update(editingId, request)
      : this.customTemplateService.create(request);

    call.subscribe({
      next: () => {
        this.saving.set(false);
        this.closeEditor();
        this.load();
      },
      error: (err: unknown) => {
        this.saving.set(false);

        if (isClash(err)) {
          this.saveError.set(
            'Šablon nije sačuvan jer je u istom trenutku izmenjen ili obrisan na drugom mestu. ' +
              'Ako ga sačuvaš ponovo, tvoja verzija zamenjuje tu izmenu.',
          );
          this.refreshTemplates();
          return;
        }

        this.saveError.set(
          this.templateErrorMessage(
            err,
            editingId
              ? 'Šablon nije sačuvan. Možda je u međuvremenu obrisan: osveži ekran i pokušaj ponovo.'
              : `Šablon nije sačuvan. Proveri podatke; ličnih šablona može biti najviše ${this.limits.maxTemplates}.`,
            'Šablon nije sačuvan. Proveri podatke i pokušaj ponovo.',
          ),
        );
      },
    });
  }

  protected requestDelete(templateId: string): void {
    this.confirmingDeleteId.set(templateId);
    this.saveError.set(null);
  }

  protected cancelDelete(): void {
    this.confirmingDeleteId.set(null);
  }

  protected confirmDelete(templateId: string): void {
    if (this.deletingId()) {
      return;
    }

    this.deletingId.set(templateId);

    this.customTemplateService.delete(templateId).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.confirmingDeleteId.set(null);
        this.load();
      },
      error: (err: unknown) => {
        this.deletingId.set(null);
        this.confirmingDeleteId.set(null);

        // Spisak na ekranu više ne opisuje ono što je na serveru.
        if (isAlreadyGone(err)) {
          this.saveError.set('Šablon je već obrisan na drugom mestu.');
          this.load();
          return;
        }

        this.saveError.set(
          this.templateErrorMessage(
            err,
            'Šablon nije obrisan. Ako ga čeka blok plana koji još nije napravljen, obriši taj plan ' +
              'ili sačekaj da blok bude napravljen.',
            'Šablon nije obrisan.',
          ),
        );
      },
    });
  }

  /**
   * Server svako odbijanje šablona šalje pod istim opštim naslovom, koji se drugde čita kao
   * greška o bloku, a razlog u produkciji ne stiže. Zato ekran sam kaže šta je mogao da bude.
   */
  private templateErrorMessage(err: unknown, refused: string, fallback: string): string {
    if (err instanceof HttpErrorResponse && err.error?.title === 'Mesocycle generation failed.') {
      return refused;
    }

    return extractErrorMessage(err, fallback);
  }

  /** Pravo u čarobnjak, sa ovim šablonom u svakom bloku. */
  protected planFrom(templateId: string): void {
    void this.router.navigate(['/plan'], { queryParams: { novi: 1, sablon: `custom:${templateId}` } });
  }
}
