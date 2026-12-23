import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { forkJoin } from 'rxjs';
import { extractErrorMessage } from '../../core/api/http-error';
import { CustomTemplateService } from '../../core/api/custom-template.service';
import { ExerciseService } from '../../core/api/exercise.service';
import {
  CustomTemplateDto,
  ExerciseDto,
  SaveCustomTemplateRequest,
  TEMPLATE_LIMITS,
} from '../../core/models/training.models';
import { Loading } from '../../shared/components/loading/loading';
import { repRangeLabel } from '../../shared/rep-range-label';
import { commitNumber } from '../../shared/number-field';

/** Vežba u danu koji se sastavlja. Drži se identifikator, naziv se čita iz kataloga. */
interface DraftExercise {
  exerciseId: string;
  sets: number;
  repRangeMin: number;
  repRangeMax: number;
}

interface DraftDay {
  name: string;
  exercises: DraftExercise[];
}

/** Donja granica opsega je iznad gornje; takav šablon se ne čuva. */
function isInverted(exercise: { repRangeMin: number; repRangeMax: number }): boolean {
  return exercise.repRangeMin > exercise.repRangeMax;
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
  /** Propisana ponavljanja: `8-12`, ili samo `5` kada je propisan tacan broj. */
  protected repRange(repRangeMin: number, repRangeMax: number): string {
    return repRangeLabel(repRangeMin, repRangeMax);
  }

  private readonly customTemplateService = inject(CustomTemplateService);
  private readonly exerciseService = inject(ExerciseService);
  private readonly router = inject(Router);

  protected readonly limits = TEMPLATE_LIMITS;

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly templates = signal<CustomTemplateDto[]>([]);
  protected readonly exercises = signal<ExerciseDto[]>([]);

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
    }).subscribe({
      next: ({ templates, exercises }) => {
        this.templates.set(templates);
        this.exercises.set(exercises);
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

  protected startNew(): void {
    this.editingId.set(null);
    this.name.set('');
    this.days.set([this.newDay(1)]);
    this.saveError.set(null);
  }

  protected startEdit(template: CustomTemplateDto): void {
    this.editingId.set(template.id);
    this.name.set(template.name);
    this.days.set(
      template.days.map((day) => ({
        name: day.name,
        exercises: day.exercises.map((exercise) => ({
          exerciseId: exercise.exerciseId,
          sets: exercise.sets,
          repRangeMin: exercise.repRangeMin,
          repRangeMax: exercise.repRangeMax,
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
    return { name: `Dan ${index}`, exercises: [] };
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

    return this.exercises().filter((exercise) => !taken.has(exercise.id));
  }

  /** Da li je vežba izolaciona; vežba koje nema u katalogu se čita kao složena. */
  private isIsolation(exerciseId: string): boolean {
    return this.exercises().find((exercise) => exercise.id === exerciseId)?.type === 'Isolation';
  }

  /** Najviše ponavljanja koje vežba sme da dobije: izolacija 20, složena 12. */
  protected maxRepsFor(exerciseId: string): number {
    return this.isIsolation(exerciseId) ? this.limits.maxIsolationReps : this.limits.maxReps;
  }

  /**
   * Nova vežba kreće od opsega koji bi dobila i u ugrađenom šablonu - izolacija 10-20,
   * složena 8-12 - uz 3 serije; svaka vrednost je odmah izmenjiva.
   */
  protected addExercise(dayIndex: number, exerciseId: string): void {
    if (!exerciseId || !this.canAddExercise(dayIndex)) {
      return;
    }

    const range = this.isIsolation(exerciseId)
      ? { repRangeMin: this.limits.isolationMinReps, repRangeMax: this.limits.maxIsolationReps }
      : { repRangeMin: this.limits.compoundMinReps, repRangeMax: this.limits.maxReps };

    this.days.update((days) =>
      days.map((day, index) =>
        index === dayIndex
          ? {
              ...day,
              exercises: [
                ...day.exercises,
                { exerciseId, sets: 3, ...range },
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

  /** Opseg čija je donja granica iznad gornje: šablon se takav ne čuva (vidi `setExerciseNumber`). */
  protected isInverted(exercise: { repRangeMin: number; repRangeMax: number }): boolean {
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
    field: 'sets' | 'repRangeMin' | 'repRangeMax',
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
        : { min: this.limits.minReps, max: this.maxRepsFor(exercise.exerciseId) };
    const clamped = commitNumber(
      value,
      exercise[field],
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
