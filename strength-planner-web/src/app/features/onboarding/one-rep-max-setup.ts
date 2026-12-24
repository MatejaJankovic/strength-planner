import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { catchError, forkJoin, map, of } from 'rxjs';
import { MatIconModule } from '@angular/material/icon';
import { Loading } from '../../shared/components/loading/loading';
import { extractErrorMessage } from '../../core/api/http-error';
import { ExerciseService } from '../../core/api/exercise.service';
import { MesocycleService } from '../../core/api/mesocycle.service';
import { OneRepMaxService } from '../../core/api/one-rep-max.service';
import { REGISTRATION_STEP_COUNT } from '../../core/models/auth.models';
import { ExerciseDto } from '../../core/models/training.models';
import { Term } from '../../shared/components/term/term';
import { WizardShell } from '../../shared/components/wizard-shell/wizard-shell';
import { TIMED } from '../../shared/amount-label';
import { ExerciseWithoutMax, exercisesWithoutMax } from '../../shared/exercises-without-max';
import { staleMaxAgeWeeks, weeksLabel } from '../../shared/stale-max-age';
import { formatKg } from '../../shared/decimal';
import { commitNumber } from '../../shared/number-field';
import { DecimalLabelPipe } from '../../shared/number-pipes';

const MAIN_LIFT_NAMES = ['Back Squat', 'Bench Press', 'Deadlift', 'Overhead Press', 'Barbell Row'];
const STEP = 2.5;
const MIN = 0;
const MAX = 500;

interface LiftRow {
  exerciseId: string;
  name: string;
  savedValueKg: number | null;
  /** Zapis iza prikazane vrednosti — ono što brisanje uklanja. */
  savedRecordId: string | null;
  savedSource: string | null;
  /**
   * Koliko je nedelja star prikazani maksimum, kad je stariji od prozora od kog plan
   * polazi; inače null. Plan ga tada ipak koristi, pa ekran mora da kaže koliko je star.
   */
  savedAgeWeeks: number | null;
  /**
   * Vezba koju opterecuje telo. Njen maksimum je UKUPNO opterecenje (telo + dodato), pa
   * rucno uneto „100" ne znaci nista odredjeno — ni 100 kg na pojasu, ni 100 ukupno.
   * Server takav unos odbija, pa se polje za broj ne nudi.
   *
   * Unos test-serije se nudi i ovde, i tu dvosmislenosti nema: kilogrami su ono sto je
   * dodato, a telo server sam pridoda iz profila. Za ovakvu vezbu je to jedini nacin da
   * dobije startno opterecenje bez odradjenog treninga.
   */
  isBodyweight: boolean;
}

interface TestSetDraft {
  weightKg: number;
  reps: number;
  rir: number;
}

@Component({
  selector: 'app-one-rep-max-setup',
  imports: [FormsModule, MatIconModule, DecimalLabelPipe, NgTemplateOutlet, Loading, Term, WizardShell],
  templateUrl: './one-rep-max-setup.html',
  styleUrl: './one-rep-max-setup.scss',
})
export class OneRepMaxSetup {
  /**
   * Napomena da unos nije obavezan. Jedan string, jer ga čitaju oba prikaza ekrana —
   * ranije je isto rečenica stajala i ovde i u čarobnjaku, i dve kopije su se već
   * razišle po crtici.
   */
  protected readonly weeksLabel = weeksLabel;

  protected readonly optionalNote =
    'Ne moraš uneti sve - vežbe bez maksimuma prvi put upisuješ po osećaju.';

  protected readonly stepCount = REGISTRATION_STEP_COUNT;
  protected readonly stepIndex = REGISTRATION_STEP_COUNT - 1;

  private readonly exerciseService = inject(ExerciseService);
  private readonly oneRepMaxService = inject(OneRepMaxService);
  private readonly mesocycleService = inject(MesocycleService);
  private readonly router = inject(Router);

  /**
   * Kuda vodi dugme na dnu. Sa napomene na ekranu Trening i sa tek napravljenog plana se dolazi pred trening, pa
   * povratak na plan tu ne vodi ničemu.
   */
  private readonly beforeWorkout = toSignal(
    inject(ActivatedRoute).queryParamMap.pipe(map((params) => params.get('posle') === 'trening')),
  );
  private readonly nextUrl = computed(() => (this.beforeWorkout() ? '/workout' : '/plan'));
  protected readonly nextLabel = computed(() => (this.beforeWorkout() ? 'Nastavi na trening' : 'Nastavi na plan'));

  /**
   * Da li je ekran poslednji korak registracije ili samostalna izmena maksimuma.
   *
   * Isti ekran služi za oba: čarobnjak ga otvara sa `?wizard=1` i tada nosi traku
   * napretka i dugme „Nastavi na plan", a sa profila se otvara bez parametra i tada nosi
   * svoje zaglavlje. Bez toga bi vraćeni korisnik čitao „Korak 8 od 8" nad ekranom koji
   * nije deo nikakve registracije.
   */
  protected readonly inWizard = toSignal(
    inject(ActivatedRoute).queryParamMap.pipe(map((params) => params.get('wizard') === '1')),
    { initialValue: false },
  );

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly savingId = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);

  /** „Sačuvaj i nastavi“ čeka odgovor servera; redovi su dotle zaključani. */
  protected readonly continuing = signal(false);

  /** „Nastavi na plan“ je zatekao otkucano, a nesačuvano, i pita šta s tim. */
  protected readonly confirmingContinue = signal(false);

  /** Greška čuvanja pri nastavku, prikazana uz dugmad pri dnu, ne na vrhu dugačke strane. */
  protected readonly continueError = signal<string | null>(null);

  /**
   * Vežbe tekućeg bloka koje pri otvaranju ekrana nisu imale maksimum. Pamti se zatečeno stanje: red ne sme da
   * promeni mesto čim se maksimum sačuva.
   */
  protected readonly blockExercises = signal<ExerciseWithoutMax[]>([]);

  private readonly extraIds = signal<string[]>([]);
  private readonly drafts = signal<Record<string, number>>({});
  protected readonly exerciseToAdd = signal<string>('');

  /**
   * Redovi kod kojih je otvoren unos test-serije.
   *
   * Postoje dva puta do početnog maksimuma: uneti poznat 1RM, ili
   * prijaviti seriju iz koje ga sistem proceni. Drugi je do sada nedostajao — a za vežbu
   * koju diže telo je jedini mogući, jer se njen maksimum ne može uneti jednoznačno.
   */
  private readonly openSetForms = signal<Record<string, boolean>>({});
  private readonly setDrafts = signal<Record<string, TestSetDraft>>({});
  protected readonly deletingId = signal<string | null>(null);

  private readonly exercises = this.exerciseService.exercises;
  private readonly oneRepMaxes = this.oneRepMaxService.oneRepMaxes;

  protected readonly rows = computed<LiftRow[]>(() => {
    const catalog = this.exercises();
    const byId = new Map(catalog.map((exercise) => [exercise.id, exercise]));
    const ormByExercise = new Map(this.oneRepMaxes().map((orm) => [orm.exerciseId, orm]));

    const ordered: { id: string; name: string }[] = [];
    const seen = new Set<string>();
    const push = (id: string, name: string) => {
      if (!seen.has(id)) {
        ordered.push({ id, name });
        seen.add(id);
      }
    };

    // 0) Vežbe na koje napomena sa ekrana Trening šalje. Ranije je ona vodila na pet glavnih vežbi, a one koje je
    // nabrojala su morale da se traže jedna po jedna u katalogu.
    for (const exercise of this.blockExercises()) {
      push(exercise.exerciseId, exercise.name);
    }
    // 1) Main compound lifts, in a deliberate order.
    for (const name of MAIN_LIFT_NAMES) {
      const match = catalog.find((exercise) => normalize(exercise.name) === normalize(name));
      if (match) {
        push(match.id, match.name);
      }
    }
    // 2) Anything the athlete already has a 1RM for.
    for (const orm of this.oneRepMaxes()) {
      push(orm.exerciseId, byId.get(orm.exerciseId)?.name ?? orm.exercise);
    }
    // 3) Extra lifts the athlete added from the catalog.
    for (const id of this.extraIds()) {
      const exercise = byId.get(id);
      if (exercise) {
        push(exercise.id, exercise.name);
      }
    }

    const now = new Date();

    return ordered.map((entry) => {
      const orm = ormByExercise.get(entry.id);
      return {
        exerciseId: entry.id,
        name: entry.name,
        savedValueKg: orm?.valueKg ?? null,
        savedRecordId: orm?.id ?? null,
        savedSource: orm?.source ?? null,
        savedAgeWeeks: orm ? staleMaxAgeWeeks(orm, now) : null,
        isBodyweight: byId.get(entry.id)?.isBodyweight ?? false,
      };
    });
  });

  /**
   * Brojac prati samo redove koji se unose. Vezba sa telesnom masom se procenjuje, pa se
   * ne broji ni u brojilac ni u imenilac - inace bi „Sacuvano 3 / 6" racunalo red koji
   * korisnik ne moze da popuni.
   */
  protected readonly enterableRows = computed(() => this.rows().filter((row) => !row.isBodyweight));

  protected readonly savedCount = computed(
    () => this.enterableRows().filter((row) => row.savedValueKg !== null).length,
  );

  protected readonly addableExercises = computed<ExerciseDto[]>(() => {
    const shown = new Set(this.rows().map((row) => row.exerciseId));
    // Vezbe sa telesnom masom se NE filtriraju: korisnik koji trazi zgib u ovom spisku
    // treba da nadje red koji mu objasni zasto se maksimum ne unosi. Kad bi ih spisak
    // precutao, ne bi bilo ni pitanja ni odgovora - samo vezba koje nema.
    return this.exercises()
      .filter((exercise) => !shown.has(exercise.id) && !exercise.isArchived && exercise.type !== TIMED)
      .sort((a, b) => a.name.localeCompare(b.name));
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    forkJoin({
      exercises: this.exerciseService.load(),
      oneRepMaxes: this.oneRepMaxService.load(),
      // U registraciji plana još nema. Bez plana (404), ili kad ne stigne, ekran radi kao i ranije.
      plan: this.inWizard() ? of(null) : this.mesocycleService.loadActive().pipe(catchError(() => of(null))),
    }).subscribe({
      next: ({ plan, oneRepMaxes }) => {
        this.blockExercises.set(plan ? exercisesWithoutMax(plan, oneRepMaxes) : []);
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

  protected valueOf(row: LiftRow): number {
    return this.drafts()[row.exerciseId] ?? row.savedValueKg ?? 0;
  }

  protected isDirty(row: LiftRow): boolean {
    return this.valueOf(row) !== (row.savedValueKg ?? 0);
  }

  protected canSave(row: LiftRow): boolean {
    return (
      !row.isBodyweight &&
      this.valueOf(row) > 0 &&
      this.isDirty(row) &&
      this.savingId() !== row.exerciseId &&
      !this.continuing()
    );
  }

  protected step(row: LiftRow, direction: 1 | -1): void {
    const next = clamp(roundToStep(this.valueOf(row) + direction * STEP), MIN, MAX);
    this.setDraft(row.exerciseId, next);
  }

  protected onInput(row: LiftRow, raw: string, field?: HTMLInputElement): void {
    // Prazno polje ovde znači „bez vrednosti“ (polje nulu i prikazuje kao prazno), a ne „zadrži
    // broj“: obrisan pogrešan unos mora da nestane, inače bi ga „Nastavi na plan“ ponudio na čuvanje.
    const value = commitNumber(raw, 0, (typed) => clamp(roundToHalf(typed), MIN, MAX), field, emptyWhenZero);
    this.setDraft(row.exerciseId, value);
  }

  protected save(row: LiftRow): void {
    if (!this.canSave(row)) {
      return;
    }

    this.savingId.set(row.exerciseId);
    this.saveError.set(null);

    this.oneRepMaxService.save({ exerciseId: row.exerciseId, valueKg: this.valueOf(row) }).subscribe({
      next: () => {
        this.savingId.set(null);
        // Drop the draft so the row reflects the freshly saved value.
        this.clearDraft(row.exerciseId);
      },
      error: (err: unknown) => {
        this.savingId.set(null);
        this.saveError.set(
          extractErrorMessage(err, `„${row.name}" nije sačuvan. Pokušaj ponovo.`),
        );
      },
    });
  }

  // --- test set -------------------------------------------------------------

  protected isSetFormOpen(row: LiftRow): boolean {
    return this.openSetForms()[row.exerciseId] === true;
  }

  protected toggleSetForm(row: LiftRow): void {
    this.saveError.set(null);
    this.openSetForms.update((open) => ({
      ...open,
      [row.exerciseId]: !open[row.exerciseId],
    }));
  }

  protected setDraftOf(row: LiftRow): TestSetDraft {
    return this.setDrafts()[row.exerciseId] ?? { weightKg: 0, reps: 5, rir: 1 };
  }

  protected setTestWeight(row: LiftRow, raw: string, field?: HTMLInputElement): void {
    // Kao i 1RM: prazno je nula (kod vežbe sa telesnom masom i ispravna vrednost: ništa dodato).
    const weightKg = commitNumber(raw, 0, (typed) => clamp(roundToHalf(typed), MIN, MAX), field, emptyWhenZero);
    this.patchSetDraft(row, { weightKg });
  }

  /**
   * Ista granica koju server primenjuje: iznad 12 ponavljanja Epley procena ne važi. Broj se vraća u
   * polje i kada je model već držao 12: drugi unos (30 posle 20) je inače ostajao ispisan, a računalo
   * se sa 12 (G4).
   */
  protected setTestReps(row: LiftRow, raw: string, field?: HTMLInputElement): void {
    const reps = commitNumber(raw, this.setDraftOf(row).reps, (typed) => clamp(Math.round(typed), 1, 12), field);
    this.patchSetDraft(row, { reps });
  }

  protected setTestRir(row: LiftRow, rir: number): void {
    this.patchSetDraft(row, { rir });
  }

  /**
   * Serija sa 0 kg je legitimna samo kod vežbe koju diže telo — tamo je opterećenje
   * vežbač. Kod ostalih nema šta da se skalira, pa server takav unos odbija.
   */
  protected canSaveSet(row: LiftRow): boolean {
    const draft = this.setDraftOf(row);

    return (
      (row.isBodyweight || draft.weightKg > 0) &&
      draft.reps >= 1 &&
      this.savingId() !== row.exerciseId &&
      !this.continuing()
    );
  }

  protected saveSet(row: LiftRow): void {
    if (!this.canSaveSet(row)) {
      return;
    }

    const draft = this.setDraftOf(row);
    this.savingId.set(row.exerciseId);
    this.saveError.set(null);

    this.oneRepMaxService
      .saveFromSet({
        exerciseId: row.exerciseId,
        weightKg: draft.weightKg,
        reps: draft.reps,
        rir: draft.rir,
      })
      .subscribe({
        next: () => {
          this.openSetForms.update((open) => ({ ...open, [row.exerciseId]: false }));
          // Nova procena ne mora da bude ona od koje plan polazi — to bira pravilo nad
          // svim zapisima. Spisak se zato čita ponovo umesto da se pogađa.
          this.reload(row, `Procena za „${row.name}" je sačuvana, ali spisak nije osvežen.`);
        },
        error: (err: unknown) => {
          this.savingId.set(null);
          this.saveError.set(
            extractErrorMessage(err, `Procena za „${row.name}" nije sačuvana. Pokušaj ponovo.`),
          );
        },
      });
  }

  // --- deleting a record ------------------------------------------------------

  protected remove(row: LiftRow): void {
    if (row.savedRecordId === null || this.deletingId() === row.exerciseId) {
      return;
    }

    this.deletingId.set(row.exerciseId);
    this.saveError.set(null);

    this.oneRepMaxService.remove(row.savedRecordId).subscribe({
      next: () => {
        this.clearDraft(row.exerciseId);
        // Brisanjem jednog zapisa na red može da dođe drugi (starija procena), pa se
        // spisak čita ponovo umesto da se pogađa šta je sada tekuća vrednost.
        this.reload(row, `„${row.name}" je obrisan, ali spisak nije osvežen.`);
      },
      error: (err: unknown) => {
        this.deletingId.set(null);
        this.saveError.set(
          extractErrorMessage(err, `„${row.name}" nije obrisan. Pokušaj ponovo.`),
        );
      },
    });
  }

  /**
   * Ponovo čita maksimume posle izmene koja može da promeni koji je zapis tekući.
   *
   * Neuspeh osvežavanja se prijavljuje, a ne guta: izmena je prošla na serveru, pa bi tiho
   * zadržan stari spisak prikazivao broj koji plan više ne koristi.
   */
  private reload(row: LiftRow, failureMessage: string): void {
    this.oneRepMaxService.load().subscribe({
      next: () => {
        this.savingId.set(null);
        this.deletingId.set(null);
      },
      error: () => {
        this.savingId.set(null);
        this.deletingId.set(null);
        this.saveError.set(failureMessage);
      },
    });
  }

  private patchSetDraft(row: LiftRow, patch: Partial<TestSetDraft>): void {
    const current = this.setDraftOf(row);
    this.setDrafts.update((drafts) => ({
      ...drafts,
      [row.exerciseId]: { ...current, ...patch },
    }));
  }

  protected addExercise(): void {
    const id = this.exerciseToAdd();
    if (!id) {
      return;
    }
    this.extraIds.update((ids) => (ids.includes(id) ? ids : [...ids, id]));
    this.exerciseToAdd.set('');
  }

  /** Otkucani maksimumi koji još nisu sačuvani. */
  protected readonly unsavedMaxima = computed(() =>
    this.enterableRows().filter(
      (row) => this.valueOf(row) > 0 && this.isDirty(row) && this.savingId() !== row.exerciseId,
    ),
  );

  /** Otvorene test-serije u koje je nešto upisano, a koje se mogu sačuvati. */
  protected readonly unsavedTestSets = computed(() =>
    this.rows().filter(
      (row) =>
        this.isSetFormOpen(row) &&
        this.setDrafts()[row.exerciseId] !== undefined &&
        (row.isBodyweight || this.setDraftOf(row).weightKg > 0),
    ),
  );

  /** Ne nastavlja se dok traje čuvanje nekog reda: njegov ishod bi se izgubio sa ekranom. */
  protected readonly canContinue = computed(() => !this.continuing() && this.savingId() === null);

  /**
   * „Nastavi na plan“ ne prelazi preko otkucanog. Ranije je samo prelazio na plan, pa je otkucan, a
   * nesačuvan maksimum nestajao bez upozorenja, a blok kretao bez njega (G6). Ali ne čuva ni naslepo:
   * broj koji je granica svela (otkucano 600, ili „142,5“ koje polje za broj pročita kao 1425) bi se
   * tada sačuvao istim tapom kojim je potvrđen, a da ga vežbač nije video. Zato pored dugmeta kaže
   * šta bi sačuvao i pita.
   */
  protected continueToPlan(): void {
    if (!this.canContinue()) {
      return;
    }

    if (this.unsavedMaxima().length === 0 && this.unsavedTestSets().length === 0) {
      void this.router.navigateByUrl(this.nextUrl());
      return;
    }

    this.continueError.set(null);
    this.confirmingContinue.set(true);
  }

  protected continueWithoutSaving(): void {
    this.confirmingContinue.set(false);
    void this.router.navigateByUrl(this.nextUrl());
  }

  protected cancelContinue(): void {
    this.confirmingContinue.set(false);
    this.continueError.set(null);
  }

  protected saveAndContinue(): void {
    if (!this.canContinue()) {
      return;
    }

    const maxima = this.unsavedMaxima().map((row) => ({ row, valueKg: this.valueOf(row) }));
    const sets = this.unsavedTestSets().map((row) => ({ row, draft: this.setDraftOf(row) }));

    this.continuing.set(true);
    this.continueError.set(null);

    forkJoin([
      ...maxima.map(({ row, valueKg }) =>
        this.oneRepMaxService.save({ exerciseId: row.exerciseId, valueKg }),
      ),
      ...sets.map(({ row, draft }) =>
        this.oneRepMaxService.saveFromSet({
          exerciseId: row.exerciseId,
          weightKg: draft.weightKg,
          reps: draft.reps,
          rir: draft.rir,
        }),
      ),
    ]).subscribe({
      next: () => {
        this.continuing.set(false);
        this.confirmingContinue.set(false);
        maxima.forEach(({ row }) => this.clearDraft(row.exerciseId));
        void this.router.navigateByUrl(this.nextUrl());
      },
      error: (err: unknown) => {
        this.continuing.set(false);
        this.continueError.set(
          extractErrorMessage(err, 'Nije sve sačuvano, pa plan ne bi krenuo od toga. Pokušaj ponovo.'),
        );
        // Deo je možda sačuvan: spisak se čita ponovo, da ekran pokaže šta je stvarno na serveru.
        this.oneRepMaxService.load().subscribe({ error: () => undefined });
      },
    });
  }

  /** Kako red izgleda u pitanju pre nastavka: „Back Squat 142,5 kg“. */
  protected maximumLabel(row: LiftRow): string {
    return `${row.name} ${formatKg(this.valueOf(row))} kg`;
  }

  protected testSetLabel(row: LiftRow): string {
    const draft = this.setDraftOf(row);
    return `${row.name}: test-serija ${formatKg(draft.weightKg)} kg × ${draft.reps}`;
  }

  private setDraft(exerciseId: string, value: number): void {
    this.drafts.update((drafts) => ({ ...drafts, [exerciseId]: value }));
  }

  private clearDraft(exerciseId: string): void {
    this.drafts.update((drafts) => {
      const next = { ...drafts };
      delete next[exerciseId];
      return next;
    });
  }
}

function normalize(name: string): string {
  return name.trim().toLowerCase();
}

/** Nula se u ovim poljima ne ispisuje: prazno polje sa „0“ kao uputom je čitljivije od broja. */
function emptyWhenZero(value: number): string {
  return value ? String(value) : '';
}

function clamp(value: number, min: number, max: number): number {
  return Math.min(Math.max(value, min), max);
}

function roundToStep(value: number): number {
  return Math.round(value / STEP) * STEP;
}

function roundToHalf(value: number): number {
  return Math.round(value * 2) / 2;
}
