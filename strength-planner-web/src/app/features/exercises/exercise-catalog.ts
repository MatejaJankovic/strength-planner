import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import { extractErrorMessage } from '../../core/api/http-error';
import { ExerciseService } from '../../core/api/exercise.service';
import { CreateExerciseRequest, ExerciseDto } from '../../core/models/training.models';
import { Loading } from '../../shared/components/loading/loading';
import { SubscreenHeader } from '../../shared/components/subscreen-header/subscreen-header';
import { formatKg } from '../../shared/decimal';
import { equipmentLabel, inMuscleOrder, muscleLabel } from '../../shared/domain-labels';
import { KgPipe } from '../../shared/number-pipes';
import { plural } from '../../shared/plural';
import { NAME_TAKEN_ON_SERVER, exerciseNameProblem } from './exercise-name';

/**
 * Vežbe: ceo katalog, korak opterećenja po vežbi, i pravljenje sopstvenih vežbi.
 *
 * Do ove runde su to bile dve odvojene kartice na ekranu profila — „Moje vežbe" i „Korak
 * opterećenja" — koje su govorile o istoj stvari sa dva mesta: jedna je nabrajala samo
 * korisničke vežbe, druga sve. Ovde je jedan red po vežbi, pa se na njemu vidi i menja
 * sve što se o toj vežbi može reći.
 *
 * Praktična posledica spajanja: pre dodavanja nove vežbe vidi se da li već postoji, jer
 * je pretraga nad istim spiskom u koji se dodaje.
 */
@Component({
  selector: 'app-exercise-catalog',
  imports: [ReactiveFormsModule, KgPipe, MatIconModule, Loading, SubscreenHeader],
  templateUrl: './exercise-catalog.html',
  styleUrl: './exercise-catalog.scss',
})
export class ExerciseCatalog {
  private readonly fb = inject(FormBuilder);
  private readonly exerciseService = inject(ExerciseService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly muscleGroups = signal<string[]>([]);
  protected readonly muscleLabel = muscleLabel;
  protected readonly equipmentLabel = equipmentLabel;
  protected readonly plural = plural;

  // --- pretraga i spisak -----------------------------------------------------

  protected readonly filter = signal('');

  /** Prikazuje li se forma za dodavanje. Zatvorena je da spisak bude prvo što se vidi. */
  protected readonly addOpen = signal(false);

  protected readonly filteredExercises = computed(() => this.matching(false));

  /** Arhivirane stoje ispod ostalih: sklonjene su iz ponude, a ne obrisane. */
  protected readonly archivedExercises = computed(() => this.matching(true));

  private matching(archived: boolean): ExerciseDto[] {
    const term = this.filter().trim().toLocaleLowerCase('sr');
    const exercises = this.exerciseService.exercises().filter((exercise) => !!exercise.isArchived === archived);

    if (term.length === 0) {
      return exercises;
    }

    return exercises.filter((exercise) => exercise.name.toLocaleLowerCase('sr').includes(term));
  }

  private readonly offered = computed(() => this.exerciseService.exercises().filter((exercise) => !exercise.isArchived));

  protected readonly customCount = computed(() => this.offered().filter((exercise) => exercise.isCustom).length);

  protected readonly totalCount = computed(() => this.offered().length);

  // --- korak opterećenja -----------------------------------------------------

  protected readonly weightStepOptions = [0.5, 1, 1.25, 2, 2.5, 5, 10];

  protected readonly savingStepId = signal<string | null>(null);
  protected readonly weightStepError = signal<string | null>(null);
  protected readonly weightStepSaved = signal<string | null>(null);

  // --- sopstvene vežbe -------------------------------------------------------

  protected readonly savingExercise = signal(false);
  protected readonly exerciseError = signal<string | null>(null);
  protected readonly exerciseSaved = signal<string | null>(null);

  protected readonly typeOptions = [
    { value: 'Compound', label: 'Složena' },
    { value: 'Isolation', label: 'Izolaciona' },
    { value: 'Timed', label: 'Na vreme' },
  ];

  private readonly allEquipment = ['Barbell', 'Dumbbell', 'Machine', 'Cable', 'Bodyweight'];

  /** Vežba koja se menja, ili null kad se dodaje nova. */
  protected readonly editing = signal<ExerciseDto | null>(null);

  /**
   * Tip vežbe koja je već u planu ili šablonu se ne menja, a sa njim ni to da li se radi sa teretom: po tome su
   * joj propisana ponavljanja. Isto pravilo drži server (`UpdateCustomAsync`).
   */
  protected readonly equipmentOptions = computed(() => {
    const exercise = this.editing();
    if (!exercise?.isInUse) {
      return this.allEquipment;
    }

    return exercise.equipment === 'Bodyweight'
      ? ['Bodyweight']
      : this.allEquipment.filter((equipment) => equipment !== 'Bodyweight');
  });

  protected readonly archivingId = signal<string | null>(null);

  /**
   * Čuvanje ili arhiviranje u toku. Dok traje, ne otvara se druga vežba: odgovor bi zatvorio njenu formu, ili bi
   * na nju ispisao grešku prethodne.
   */
  protected readonly busy = computed(() => this.savingExercise() || this.archivingId() !== null);
  protected readonly archiveError = signal<string | null>(null);

  protected readonly exerciseForm = this.fb.nonNullable.group({
    // Naziv proverava `nameProblem()`: tri razloga odbijanja imaju tri poruke (G9).
    name: [''],
    type: ['Compound', [Validators.required]],
    equipment: ['Barbell', [Validators.required]],
    primaryMuscle: ['', [Validators.required]],
  });

  private readonly secondarySelection = signal<Set<string>>(new Set());

  private readonly nameInput = viewChild<ElementRef<HTMLInputElement>>('nameInput');

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    forkJoin({
      muscles: this.exerciseService.muscleGroups(),
      // Uvek sa servera: da li je vežba u planu ili šablonu menja se na drugim ekranima.
      exercises: this.exerciseService.refresh(),
    }).subscribe({
      next: ({ muscles }) => {
        this.muscleGroups.set(inMuscleOrder(muscles, (muscle) => muscle));
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(
          extractErrorMessage(err, 'Ne mogu da učitam vežbe. Proveri vezu i pokušaj ponovo.'),
        );
      },
    });
  }

  protected back(): void {
    void this.router.navigateByUrl('/profile');
  }

  protected setFilter(term: string): void {
    this.filter.set(term);
  }

  protected toggleAdd(): void {
    if (this.busy()) {
      return;
    }

    const open = !this.addOpen();
    this.resetForm();
    this.addOpen.set(open);
  }

  protected startEdit(exercise: ExerciseDto): void {
    if (this.busy()) {
      return;
    }

    this.resetForm();
    this.editing.set(exercise);
    const primary = exercise.muscles.find((muscle) => muscle.contribution === 1)?.muscleGroup ?? '';
    this.exerciseForm.setValue({
      name: exercise.name,
      type: exercise.type,
      equipment: exercise.equipment,
      primaryMuscle: primary,
    });
    if (exercise.isInUse) {
      this.exerciseForm.controls.type.disable();
    }
    this.secondarySelection.set(
      new Set(exercise.muscles.map((muscle) => muscle.muscleGroup).filter((muscle) => muscle !== primary)),
    );
    this.addOpen.set(true);
    // Forma je na vrhu ekrana, a dugme koje je otvara može da bude daleko niz spisak.
    this.focusName();
  }

  protected cancelEdit(): void {
    const exercise = this.editing();
    this.resetForm();
    this.addOpen.set(false);
    if (exercise) {
      this.focusRow(exercise.id);
    }
  }

  private resetForm(): void {
    this.editing.set(null);
    this.exerciseError.set(null);
    this.exerciseForm.controls.type.enable();
    this.exerciseForm.reset({ name: '', type: 'Compound', equipment: 'Barbell', primaryMuscle: '' });
    this.secondarySelection.set(new Set());
  }

  protected setArchived(exercise: ExerciseDto, archived: boolean): void {
    if (this.busy()) {
      return;
    }

    this.archivingId.set(exercise.id);
    this.archiveError.set(null);
    this.exerciseSaved.set(null);
    this.exerciseService.setArchived(exercise.id, archived).subscribe({
      next: () => {
        this.archivingId.set(null);
        const closesForm = this.editing()?.id === exercise.id;
        if (closesForm) {
          this.resetForm();
          this.addOpen.set(false);
        }
        // Red prelazi u drugi spisak, pa dugme koje je pritisnuto više ne postoji. Ko je u međuvremenu nastavio
        // da kuca u formi koja ostaje otvorena, ostaje u njoj.
        if (closesForm || !this.host.nativeElement.querySelector('form')?.contains(document.activeElement)) {
          this.focusRow(exercise.id);
        }
      },
      error: (err: unknown) => {
        this.archivingId.set(null);
        this.archiveError.set(
          extractErrorMessage(err, archived ? 'Vežba nije arhivirana. Pokušaj ponovo.' : 'Vežba nije vraćena. Pokušaj ponovo.'),
        );
      },
    });
  }

  private focusRow(exerciseId: string): void {
    this.focusAfterRender(() => this.host.nativeElement.querySelector<HTMLElement>(`#own-${exerciseId}`));
  }

  /**
   * Odgovor može da stigne i kad je vežbač već otišao sa ekrana. Upis se tada ne prekida (keš treba da ga vidi),
   * ali fokus nema gde da ode, a `afterNextRender` na uništenom ekranu baca grešku.
   */
  private focusAfterRender(target: () => HTMLElement | null | undefined): void {
    if (!this.destroyRef.destroyed) {
      afterNextRender(() => target()?.focus(), { injector: this.injector });
    }
  }

  /**
   * Ponuđeni koraci za vežbu. Ako korisnik ima korak koji nije na listi (postavljen
   * direktno preko API-ja), dodaje se da select ne bi tiho pao na prvu opciju.
   */
  protected stepOptionsFor(exercise: ExerciseDto): number[] {
    if (this.weightStepOptions.includes(exercise.weightStepKg)) {
      return this.weightStepOptions;
    }

    return [...this.weightStepOptions, exercise.weightStepKg].sort((a, b) => a - b);
  }

  protected setWeightStep(exercise: ExerciseDto, select: HTMLSelectElement): void {
    const parsed = Number(select.value);
    if (Number.isNaN(parsed) || parsed === exercise.weightStepKg) {
      return;
    }

    this.saveWeightStep(exercise, parsed, select);
  }

  protected resetWeightStep(exercise: ExerciseDto): void {
    this.saveWeightStep(exercise, null);
  }

  private saveWeightStep(
    exercise: ExerciseDto,
    weightStepKg: number | null,
    select?: HTMLSelectElement,
  ): void {
    if (this.savingStepId()) {
      return;
    }

    this.savingStepId.set(exercise.id);
    this.weightStepError.set(null);
    this.weightStepSaved.set(null);

    this.exerciseService.updateWeightStep(exercise.id, weightStepKg).subscribe({
      next: (updated) => {
        this.savingStepId.set(null);
        // Server može da vrati zaokruženu vrednost; select mora da prikaže nju.
        if (select) {
          select.value = String(updated.weightStepKg);
        }
        this.weightStepSaved.set(`Korak za „${updated.name}“ je sada ${formatKg(updated.weightStepKg)} kg.`);
        setTimeout(() => this.weightStepSaved.set(null), 3200);
      },
      error: (err: unknown) => {
        this.savingStepId.set(null);
        // Angular ne prepisuje [selected] kada se model nije promenio, pa se
        // odbijena izmena mora ručno vratiti da select ne laže o stanju servera.
        if (select) {
          select.value = String(exercise.weightStepKg);
        }
        this.weightStepError.set(
          extractErrorMessage(err, 'Korak opterećenja nije sačuvan. Pokušaj ponovo.'),
        );
      },
    });
  }

  protected isSecondary(muscle: string): boolean {
    return this.secondarySelection().has(muscle);
  }

  protected toggleSecondary(muscle: string): void {
    this.secondarySelection.update((selection) => {
      const next = new Set(selection);
      if (next.has(muscle)) {
        next.delete(muscle);
      } else {
        next.add(muscle);
      }
      return next;
    });
  }

  /**
   * Šta ne valja sa upisanim nazivom, ili null. Metoda, a ne `computed`: vrednost kontrole nije signal,
   * pa bi `computed` ostao na prvoj vrednosti (runda 8). Šablon je čita pri svakoj proveri izmena.
   */
  protected nameProblem(): string | null {
    return exerciseNameProblem(
      this.exerciseForm.controls.name.value,
      // Vežbi koja se menja njen sopstveni naziv nije zauzet.
      this.exerciseService.exercises().filter((exercise) => exercise.id !== this.editing()?.id),
    );
  }

  protected saveExercise(): void {
    if (this.busy()) {
      return;
    }

    if (this.exerciseForm.invalid || this.nameProblem() !== null) {
      this.exerciseForm.markAllAsTouched();
      // Na telefonu je naziv iznad ekrana kad se pritisne „Dodaj vežbu“, pa bi poruka stajala gde se
      // ne vidi i izgledalo bi da se ništa nije desilo. Fokus dovodi polje i poruku na ekran.
      if (this.nameProblem() !== null) {
        this.focusName();
      }
      return;
    }

    const raw = this.exerciseForm.getRawValue();
    const secondary = [...this.secondarySelection()].filter(
      (muscle) => muscle !== raw.primaryMuscle,
    );
    const request: CreateExerciseRequest = {
      name: raw.name.trim(),
      type: raw.type,
      equipment: raw.equipment,
      muscles: [
        { muscleGroup: raw.primaryMuscle, contribution: 1.0 },
        ...secondary.map((muscle) => ({ muscleGroup: muscle, contribution: 0.5 })),
      ],
    };

    this.savingExercise.set(true);
    this.exerciseError.set(null);
    this.exerciseSaved.set(null);

    const editing = this.editing();
    const call = editing
      ? this.exerciseService.updateCustom(editing.id, request)
      : this.exerciseService.createCustom(request);

    call.subscribe({
      next: (exercise) => {
        this.savingExercise.set(false);
        this.exerciseSaved.set(
          editing ? `Vežba "${exercise.name}" je izmenjena.` : `Vežba "${exercise.name}" je dodata u katalog.`,
        );
        this.resetForm();
        // Forma se zatvara da se spisak vidi.
        this.addOpen.set(false);
        if (editing) {
          this.focusRow(exercise.id);
        }
        setTimeout(() => this.exerciseSaved.set(null), 4000);
      },
      error: (err: unknown) => {
        if (err instanceof HttpErrorResponse && err.status === 409) {
          this.showNameTakenOnServer();
          return;
        }

        const message = extractErrorMessage(err, 'Vežba nije sačuvana. Proveri podatke i pokušaj ponovo.');
        if (editing && !editing.isInUse && err instanceof HttpErrorResponse && err.status === 400) {
          this.showTypeLockedOnServer(editing.id, message);
          return;
        }

        this.savingExercise.set(false);
        this.exerciseError.set(message);
      },
    });
  }

  /**
   * Server je odbio naziv kao zauzet (409), a spisak na ekranu ga ne sadrži: vežbu je u međuvremenu
   * dodao drugi tab ili uređaj. Spisak se učitava ponovo, pa polje kaže koja vežba nosi naziv, i fokus
   * ga dovodi na ekran (poruka iznad forme je na telefonu van ekrana). Ako ni novi spisak ne objasni
   * odbijanje, poruka ide iznad forme.
   */
  private showNameTakenOnServer(): void {
    this.exerciseService.refresh().subscribe({
      next: () => {
        this.savingExercise.set(false);
        if (this.nameProblem() === null) {
          this.exerciseError.set(NAME_TAKEN_ON_SERVER);
        }

        this.exerciseForm.controls.name.markAsTouched();
        this.focusName();
      },
      error: () => {
        this.savingExercise.set(false);
        this.exerciseError.set(NAME_TAKEN_ON_SERVER);
        this.focusName();
      },
    });
  }

  /**
   * Izmena je odbijena, a spisak na ekranu kaže da vežba nije ni u jednom planu ili šablonu: možda je u međuvremenu
   * ušla, u drugom tabu ili uređaju. Odgovor u produkciji ne nosi razlog, pa se pita novi spisak. Ako jeste, tip i
   * oprema se vraćaju na ono što vežba nosi, polje se zaključa, a ostalo otkucano ostaje.
   */
  private showTypeLockedOnServer(exerciseId: string, message: string): void {
    this.exerciseService.refresh().subscribe({
      next: (exercises) => {
        this.savingExercise.set(false);
        const now = exercises.find((exercise) => exercise.id === exerciseId);
        if (!now?.isInUse) {
          this.exerciseError.set(message);
          return;
        }

        this.editing.set(now);
        this.exerciseForm.patchValue({ type: now.type, equipment: now.equipment });
        this.exerciseForm.controls.type.disable();
        this.exerciseError.set(
          'Vežba je u međuvremenu ušla u plan ili šablon, pa su tip i oprema vraćeni. Ostalo što je otkucano je tu.',
        );
      },
      error: () => {
        this.savingExercise.set(false);
        this.exerciseError.set(message);
      },
    });
  }

  /**
   * Fokus tek posle iscrtavanja: poruka i `aria-describedby` nastaju u istom crtanju koje fokus treba da
   * zatekne, inače čitač ekrana pročita polje bez poruke (pregled #179).
   */
  private focusName(): void {
    this.focusAfterRender(() => this.nameInput()?.nativeElement);
  }
}
