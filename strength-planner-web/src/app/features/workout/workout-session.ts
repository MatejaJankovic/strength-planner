import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  linkedSignal,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { SessionService } from '../../core/api/session.service';
import { MesocycleService } from '../../core/api/mesocycle.service';
import { mergeQueued } from '../../core/sets/queued-set';
import { SetConfirmation, SetQueue } from '../../core/sets/set-queue.service';
import { WakeLockService } from '../../core/wake-lock.service';
import {
  MesocycleDto,
  AddSetLogRequest,
  CompleteSessionResultDto,
  ExercisePlanDto,
  SessionRevisionResultDto,
  SetLogDto,
  TEMPLATE_LIMITS,
  WorkoutSessionDto,
} from '../../core/models/training.models';
import { EmptyState } from '../../shared/components/empty-state/empty-state';
import { Loading } from '../../shared/components/loading/loading';
import { workoutDayName } from '../../shared/domain-labels';
import { Term } from '../../shared/components/term/term';
import { CompletionSummary } from './completion-summary';
import { FatigueRating } from './fatigue-rating';
import { correctionNote, recalculates, revisionNotes } from './correction-note';
import { currentExercisePlanId } from './current-exercise';
import { isCalibrationEntry } from './calibration';
import { ExerciseCard, SwapChoice } from './exercise-card';
import { joinNames, untouchedExercises } from './finish-check';
import { NoteField } from './note-field';
import { SetDraft, initialDraft, isLoggable } from './set-draft';
import { AddExercise } from './add-exercise';
import { RestTimer } from './rest-timer';
import { RestTimerService } from './rest-timer.service';

/** Dva dodira na „Dodaj seriju” u ovom razmaku su jedan: upis više ne čeka server, pa ne čeka ni dugme. */
export const DOUBLE_TAP_MS = 1_000;

@Component({
  selector: 'app-workout-session',
  imports: [
    MatIconModule,
    ExerciseCard,
    EmptyState,
    Loading,
    CompletionSummary,
    NoteField,
    RestTimer,
    AddExercise,
    FatigueRating,
    Term,
  ],
  templateUrl: './workout-session.html',
  styleUrl: './workout-session.scss',
})
export class WorkoutSession {
  protected readonly workoutDayName = workoutDayName;

  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly sessionService = inject(SessionService);
  private readonly wakeLock = inject(WakeLockService);
  private readonly restTimer = inject(RestTimerService);
  private readonly queue = inject(SetQueue);
  private readonly mesocycles = inject(MesocycleService);

  private readonly sessionId = this.route.snapshot.paramMap.get('id') ?? '';

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly starting = signal(false);
  protected readonly skipping = signal(false);

  // Zamena vežbe za ostatak bloka: koja kartica je otvorila izbor, šta je ponuđeno i šta je
  // izabrano. Ponuda je null dok se učitava.
  protected readonly swapPlanId = signal<string | null>(null);
  protected readonly swapping = signal(false);
  protected readonly completing = signal(false);
  /** Pitanje pre završetka kad cele vežbe nisu odrađene; vidi `finish-check.ts`. */
  protected readonly confirmingFinish = signal(false);
  protected readonly untouchedNames = computed(() =>
    joinNames(untouchedExercises(this.session()?.exercisePlans ?? [])),
  );
  private readonly injector = inject(Injector);
  private readonly finishCheckTitle = viewChild<ElementRef<HTMLElement>>('finishCheckTitle');
  private readonly finishButton = viewChild<ElementRef<HTMLButtonElement>>('finishButton');
  // Odgovor o umoru (1-5) koji ide uz „Završi trening"; null kad vežbač ne odgovara.
  protected readonly fatigueRating = signal<number | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly toast = signal<string | null>(null);

  /** Trening kakav ima server. */
  private readonly serverSession = signal<WorkoutSessionDto | null>(null);
  /** Ono što server ima, sa serijama koje čekaju na telefonu preko toga: to ekran pokazuje. */
  protected readonly session = computed(() => mergeQueued(this.serverSession(), this.queue.items()));
  /** Serije ovog treninga koje server još nema u ovom obliku. Dok ih ima, trening se ne završava. */
  protected readonly waiting = computed(() => {
    const id = this.serverSession()?.id;
    return this.queue.items().filter((set) => set.sessionId === id);
  });
  protected readonly refused = computed(() => this.waiting().some((set) => set.status === 'rejected'));
  private readonly lastAddedAt = new Map<string, number>();
  protected readonly summary = signal<CompleteSessionResultDto | null>(null);

  // Ispravka završenog treninga: izmene serija se upisuju odmah, a preračun (procena,
  // težine, ocena nedelje) tek kad se ispravka sačuva.
  protected readonly correcting = signal(false);
  protected readonly revising = signal(false);
  // Upisi serija koji su u toku. Čuvanje ispravke čeka da se završe, jer bi inače stiglo na
  // server pre poslednje izmene i ostavilo je nepreračunatu.
  protected readonly writesInFlight = signal(0);
  protected readonly revision = signal<SessionRevisionResultDto | null>(null);

  private readonly drafts = signal<Record<string, SetDraft>>({});
  private readonly editingSetId = signal<Record<string, string | null>>({});

  /**
   * Kartica koju je lifter sam otvorio, ili `null` kad je sve sam skupio. `undefined` znači da ekran prati
   * tekuću vežbu (`current-exercise.ts`), pa se posle poslednje serije sam otvara sledeća.
   *
   * Izbor se briše pri svakoj promeni stanja treninga: kartica otvorena tokom treninga ne ostaje otvorena
   * kad se trening završi ili preskoči, pregled plana pre početka ne vodi trening, a izbor ne oživljava
   * kad se trening vrati u stanje u kome je napravljen (otkazan početak, pa nov početak; pregled #184).
   */
  private readonly chosenOpen = linkedSignal<string | null, { planId: string | null } | undefined>({
    source: () => this.status(),
    computation: () => undefined,
  });

  /** Jedina otvorena kartica; ostale su skupljene u red. */
  protected readonly openPlanId = computed(() => {
    const session = this.session();
    if (!session) {
      return null;
    }

    const chosen = this.chosenOpen();
    if (chosen && (chosen.planId === null || session.exercisePlans.some((plan) => plan.id === chosen.planId))) {
      return chosen.planId;
    }

    return currentExercisePlanId(session.status, session.exercisePlans);
  });
  protected readonly savingPlanId = signal<string | null>(null);

  protected readonly status = computed(() => this.session()?.status ?? null);
  protected readonly isPlanned = computed(() => this.status() === 'Planned');
  protected readonly isInProgress = computed(() => this.status() === 'InProgress');
  protected readonly isCompleted = computed(() => this.status() === 'Completed');
  protected readonly isSkipped = computed(() => this.status() === 'Skipped');

  /** U treningu postoji ijedna serija, i ona koja još čeka na telefonu. */
  protected readonly hasAnySet = computed(() =>
    (this.session()?.exercisePlans ?? []).some((plan) => plan.setLogs.length > 0),
  );

  protected readonly cancellingStart = signal(false);

  /**
   * Drugi trening istog bloka koji je već u toku, kad ovaj tek treba da počne. Dva treninga u toku
   * su bila moguća bez ikakvog upozorenja (G7); sada se pita pre drugog početka.
   */
  protected readonly otherInProgress = signal<{ id: string; label: string } | null>(null);

  protected readonly correction = computed(() => this.session()?.correction ?? null);
  /** Unos serija je otvoren dok trening traje i dok se završen trening ispravlja. */
  // Dok se početak otkazuje, unos je zatvoren: serija poslata u tom trenutku završila bi u treningu
  // koji se vraća na plan (server je tada i odbija).
  protected readonly canEnterSets = computed(
    () => (this.isInProgress() && !this.cancellingStart()) || this.correcting(),
  );
  protected readonly correctionText = computed(() =>
    correctionNote(this.correction(), this.correcting()),
  );
  protected readonly savesCorrection = computed(() => recalculates(this.correction()));
  protected readonly revisionTexts = computed(() =>
    revisionNotes(this.revision(), this.session()?.weekNumber ?? 0),
  );
  protected readonly summaryTitle = computed(() =>
    this.revision() ? 'Ispravka sačuvana' : 'Trening završen',
  );

  protected readonly loggedSetCount = computed(() =>
    (this.session()?.exercisePlans ?? []).reduce((total, plan) => total + plan.setLogs.length, 0),
  );

  /** Ekran je upaljen zbog treninga; ekran treninga to kaže, da se zna zašto se telefon ne gasi. */
  protected readonly screenStaysOn = this.wakeLock.active;

  constructor() {
    // Pitanje važi dok ima neodrađenih vežbi. Kad ih više nema, pitanje se zaboravlja, a ne samo skriva:
    // inače bi se samo vratilo pri sledećoj vežbi bez serije (dodavanje, brisanje), bez novog dodira na
    // „Završi trening“ (pregled).
    effect(() => {
      if (this.untouchedNames() === '') {
        untracked(() => this.confirmingFinish.set(false));
      }
    });

    this.queue.confirmed$.pipe(takeUntilDestroyed()).subscribe((confirmation) => this.onConfirmed(confirmation));
    this.load();

    // Ekran se drži upaljenim samo dok trening traje: ne dok se pregleda ili ispravlja završen.
    // Isto važi za pauzu između serija: završen ili preskočen trening nema pauzu koja teče.
    effect(() => {
      if (this.isInProgress()) {
        void this.wakeLock.hold();
      } else {
        void this.wakeLock.release();
        this.restTimer.stop();
      }
    });

    inject(DestroyRef).onDestroy(() => {
      void this.wakeLock.release();
      this.restTimer.stop();
    });
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    const confirmed = this.queue.confirmationsFor(this.sessionId);
    this.sessionService.getById(this.sessionId).subscribe({
      next: (session) => {
        // Serija potvrđena dok je odgovor putovao možda nije u njemu; ekran bi je izgubio.
        if (this.queue.confirmationsFor(this.sessionId) !== confirmed) {
          this.load();
          return;
        }

        this.take(session);
        this.initDrafts(this.session() ?? session);
        // Izmene serija koje nisu sačuvane preživljavaju osvežavanje ekrana: server ih pamti. Isto važi za
        // serije ispravke koje još čekaju na telefonu.
        this.correcting.set(
          session.correction?.canCorrect === true &&
            (session.correction.revisionPending === true ||
              (session.status === 'Completed' && this.waiting().length > 0)),
        );
        // Ono što čeka pokušava se odmah, a ne tek posle razmaka.
        if (this.waiting().length > 0) {
          void this.queue.flush();
        }
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(
          extractErrorMessage(err, 'Ne mogu da učitam trening. Proveri vezu i pokušaj ponovo.'),
        );
      },
    });
  }

  /** Preuzima trening sa servera i iz reda izbacuje serije koje on već ima. */
  private take(session: WorkoutSessionDto): void {
    this.serverSession.set(session);
    if (session.correction?.canCorrect && session.correction.revisionPending) {
      this.correcting.set(true);
    }
    this.queue.reconcile(
      session.id,
      new Set(session.exercisePlans.flatMap((plan) => plan.setLogs.map((log) => log.id))),
    );
  }

  /** Ponovo čita trening bez vraćanja ekrana na učitavanje i bez diranja unosa. */
  private refreshSilently(): void {
    const confirmed = this.queue.confirmationsFor(this.sessionId);
    this.sessionService.getById(this.sessionId).subscribe({
      next: (session) => {
        if (this.queue.confirmationsFor(this.sessionId) !== confirmed) {
          this.refreshSilently();
          return;
        }

        this.take(session);
      },
      error: () => undefined,
    });
  }

  private onConfirmed(confirmation: SetConfirmation): void {
    if (confirmation.sessionId !== (this.serverSession()?.id ?? this.sessionId)) {
      return;
    }

    if (confirmation.kind === 'elsewhere') {
      this.refreshSilently();
      return;
    }

    if (confirmation.kind === 'saved') {
      const saved = confirmation.set;
      this.updatePlanSets(confirmation.planId, (logs) =>
        logs.some((log) => log.id === saved.id)
          ? logs.map((log) => (log.id === saved.id ? saved : log))
          : [...logs, saved],
      );
    } else {
      this.removeSet(confirmation.planId, confirmation.id);
    }

    this.markPending();
  }

  private initDrafts(session: WorkoutSessionDto): void {
    const drafts: Record<string, SetDraft> = {};
    for (const plan of session.exercisePlans) {
      drafts[plan.id] = initialDraft(plan);
    }
    this.drafts.set(drafts);
  }

  // --- draft accessors ------------------------------------------------------

  protected draftOf(planId: string): SetDraft {
    return this.drafts()[planId] ?? { weightKg: 0, reps: 1, seconds: null, rir: 0, isFailure: false };
  }

  /**
   * Posle upisa otkaz se gasi. Težina, ponavljanja i RIR se namerno pamte za sledeću
   * seriju, ali otkaz ne: zaboravljena kvačica bi nemo spustila sledeći trening za
   * do 10%, a korisnik ne bi imao razlog da je traži.
   */
  private clearFailureDraft(planId: string): void {
    if (this.draftOf(planId).isFailure) {
      this.patchDraft(planId, { isFailure: false });
    }
  }

  protected patchDraft(planId: string, patch: Partial<SetDraft>): void {
    this.drafts.update((drafts) => ({
      ...drafts,
      [planId]: { ...this.draftOf(planId), ...patch },
    }));
  }

  // --- start / complete -----------------------------------------------------

  /** Vežba se dodaje u trening koji čeka ili traje, dok dan ne dostigne granicu koju ima i lični šablon. */
  protected canAddExercise(): boolean {
    return (
      (this.isPlanned() || this.isInProgress()) &&
      (this.session()?.exercisePlans.length ?? 0) < TEMPLATE_LIMITS.maxExercisesPerDay
    );
  }

  /**
   * Trening posle dodavanja ili uklanjanja vežbe. Unos dobijaju samo kartice koje ga još nemaju:
   * nesačuvani unosi na ostalim karticama ostaju.
   */
  protected onBlockEdited(session: WorkoutSessionDto, message: string): void {
    this.serverSession.set(session);
    this.drafts.update((drafts) => {
      const next = { ...drafts };
      for (const plan of session.exercisePlans) {
        next[plan.id] ??= initialDraft(plan);
      }
      return next;
    });
    this.actionError.set(null);
    this.showToast(message);
  }

  /**
   * Otvara ili skuplja karticu. Kartica koja se skuplja ne zadržava otvoren izbor zamene ni izmenu
   * serije: ne vide se, a izmena bi čekala na kartici koju lifter više ne gleda.
   */
  protected setExpanded(planId: string, expanded: boolean): void {
    const previous = this.openPlanId();
    if (previous !== null && (previous !== planId || !expanded)) {
      this.setSwapOpen(previous, false);
      if (this.editingId(previous) !== null) {
        this.cancelEdit(previous);
      }
    }

    this.chosenOpen.set({ planId: expanded ? planId : null });
  }

  /** Izbor zamene je otvoren na najviše jednoj kartici. */
  protected setSwapOpen(planId: string, open: boolean): void {
    if (open) {
      this.swapPlanId.set(planId);
      this.actionError.set(null);
    } else if (this.swapPlanId() === planId) {
      this.swapPlanId.set(null);
    }
  }

  /** Jedna zamena u isto vreme za ceo trening: dok čeka, nijedna kartica ne šalje drugu. */
  protected confirmSwap(plan: ExercisePlanDto, choice: SwapChoice): void {
    if (this.swapping()) {
      return;
    }
    this.swapping.set(true);
    const { exerciseId, thisSessionOnly } = choice;
    const isReturn = !!plan.replacedExerciseId && exerciseId === plan.replacedExerciseId;

    this.sessionService.substitute(plan.id, exerciseId, thisSessionOnly).subscribe({
      next: (session) => {
        this.serverSession.set(session);
        // Samo zamenjena kartica dobija nov unos; nesačuvani unosi na ostalim karticama ostaju.
        const swapped = session.exercisePlans.find((candidate) => candidate.id === plan.id);
        if (swapped) {
          this.patchDraft(plan.id, initialDraft(swapped));
        }
        this.swapping.set(false);
        this.swapPlanId.set(null);
        this.showToast(
          isReturn
            ? 'Vežba bloka je vraćena.'
            : thisSessionOnly
              ? 'Vežba je zamenjena samo za ovaj trening.'
              : 'Vežba je zamenjena do kraja bloka.',
        );
      },
      error: (err: unknown) => {
        this.swapping.set(false);
        this.actionError.set(extractErrorMessage(err, 'Zamena nije sačuvana. Pokušaj ponovo.'));
      },
    });
  }

  /**
   * Trening koji se neće odraditi. Ništa se ne briše — propis ostaje, a „Vrati na plan"
   * ga vraća. Postoji zato što je nedelja sa rupom inače ostajala otvorena zauvek: nije
   * se ocenjivala, granice iz nje nisu učile, a sledeći blok plana se nije generisao.
   */
  protected skip(): void {
    if (this.skipping()) {
      return;
    }
    this.skipping.set(true);
    this.actionError.set(null);

    this.sessionService.skip(this.sessionId).subscribe({
      next: (session) => {
        this.serverSession.set(session);
        this.skipping.set(false);
        this.showToast('Trening je preskočen.');
      },
      error: (err: unknown) => {
        this.skipping.set(false);
        this.actionError.set(
          extractErrorMessage(err, 'Ne mogu da preskočim trening. Pokušaj ponovo.'),
        );
      },
    });
  }

  protected unskip(): void {
    if (this.skipping()) {
      return;
    }
    this.skipping.set(true);
    this.actionError.set(null);

    this.sessionService.unskip(this.sessionId).subscribe({
      next: (session) => {
        this.serverSession.set(session);
        this.initDrafts(session);
        this.skipping.set(false);
        this.showToast('Trening je vraćen na plan.');
      },
      error: (err: unknown) => {
        this.skipping.set(false);
        this.actionError.set(
          extractErrorMessage(err, 'Ne mogu da vratim trening na plan. Pokušaj ponovo.'),
        );
      },
    });
  }

  /**
   * Pre početka proverava da li u bloku već traje drugi trening; ako traje, pita (G7). Plan se čita
   * sa servera, ne iz keša: keš ume da zastari (drugi tab, završen ili preskočen trening), a početak
   * je redak i namerni korak. Neuspeh tog čitanja ne zaustavlja početak.
   */
  protected start(): void {
    if (this.starting()) {
      return;
    }
    this.actionError.set(null);
    this.starting.set(true);
    this.mesocycles.loadActive().subscribe({
      next: (plan) => {
        this.starting.set(false);
        this.startUnlessAnotherIsUnderway(plan);
      },
      error: () => {
        this.starting.set(false);
        this.startAnyway();
      },
    });
  }

  private startUnlessAnotherIsUnderway(plan: MesocycleDto): void {
    for (const week of plan.weeks) {
      const other = week.sessions.find(
        (candidate) => candidate.status === 'InProgress' && candidate.id !== this.sessionId,
      );
      if (other) {
        this.otherInProgress.set({ id: other.id, label: `${workoutDayName(other.dayLabel)}, nedelja ${week.weekNumber}` });
        return;
      }
    }

    this.startAnyway();
  }

  /**
   * Otvara započeti trening. Preko `/workout` bez upisa u istoriju, jer ruter za istu rutu sa drugim
   * id-jem zadržava ovu komponentu, a ona id čita jednom: adresa bi pokazivala drugi trening, a ekran
   * i dugmad bi ostali na ovom (nađeno uživo, pri prvoj proveri ove izmene).
   */
  /** Otvara započeti trening; ekran se pravi iznova (SessionRouteReuseStrategy). */
  protected openOtherInProgress(): void {
    const other = this.otherInProgress();
    this.otherInProgress.set(null);
    if (other) {
      void this.router.navigate(['/session', other.id]);
    }
  }

  protected dismissSecondStart(): void {
    this.otherInProgress.set(null);
  }

  /**
   * „Otkaži početak“ čeka da sve serije stignu do servera i da nijedna izmena ne bude u toku: tek tada
   * se zna da trening zaista nema nijednu seriju.
   */
  protected readonly canCancelStart = computed(
    () =>
      !this.hasAnySet() &&
      !this.cancellingStart() &&
      this.waiting().length === 0 &&
      this.writesInFlight() === 0 &&
      this.savingPlanId() === null,
  );

  protected startAnyway(): void {
    if (this.starting()) {
      return;
    }
    this.otherInProgress.set(null);
    this.starting.set(true);
    this.actionError.set(null);

    this.sessionService.start(this.sessionId).subscribe({
      next: (session) => {
        this.serverSession.set(session);
        this.initDrafts(session);
        this.starting.set(false);
      },
      error: (err: unknown) => {
        this.starting.set(false);
        this.actionError.set(extractErrorMessage(err, 'Ne mogu da započnem trening. Pokušaj ponovo.'));
      },
    });
  }

  /**
   * Vraća na plan trening započet greškom (G3). Do sada je jedini izlaz bio „Završi trening“, koji je
   * prolazio i bez ijedne serije. Nudi se samo dok nema nijedne serije, ni one koja čeka na telefonu.
   */
  protected cancelStart(): void {
    if (!this.canCancelStart()) {
      return;
    }
    this.cancellingStart.set(true);
    this.actionError.set(null);

    this.sessionService.cancelStart(this.sessionId).subscribe({
      next: (session) => {
        this.serverSession.set(session);
        this.initDrafts(session);
        this.cancellingStart.set(false);
        this.restTimer.stop();
        this.mesocycles.reset();
        this.showToast('Trening je vraćen na plan.');
      },
      error: (err: unknown) => {
        this.cancellingStart.set(false);
        this.actionError.set(extractErrorMessage(err, 'Ne mogu da vratim trening na plan. Pokušaj ponovo.'));
      },
    });
  }

  /** „Nastavi trening“: pitanje se zatvara, a fokus se vraća na dugme za završetak. */
  protected keepTraining(): void {
    this.confirmingFinish.set(false);
    afterNextRender(() => this.finishButton()?.nativeElement.focus(), { injector: this.injector });
  }

  /** @param confirmed lifter je već odgovorio „Završi ipak“ na pitanje o neodrađenim vežbama. */
  protected complete(confirmed = false): void {
    // Server računa sledeće težine iz serija koje ima; dok neka čeka na telefonu, trening se ne završava.
    if (this.waiting().length > 0) {
      void this.queue.flush();
      return;
    }

    if (this.completing()) {
      return;
    }

    if (!confirmed && this.untouchedNames() !== '') {
      this.confirmingFinish.set(true);
      // Dugme koje je pritisnuto nestaje, pa fokus ide na pitanje: inače pada na stranu, a čitač ekrana
      // ne kaže ništa (pregled).
      afterNextRender(() => this.finishCheckTitle()?.nativeElement.focus(), { injector: this.injector });
      return;
    }
    this.confirmingFinish.set(false);
    this.completing.set(true);
    this.actionError.set(null);

    this.sessionService.complete(this.sessionId, this.fatigueRating()).subscribe({
      next: (result) => {
        // Bez ijedne serije server trening beleži kao preskočen (G3): tada nema rezimea.
        if (result.status === 'Skipped') {
          this.serverSession.update((session) => (session ? { ...session, status: 'Skipped' } : session));
          this.completing.set(false);
          this.mesocycles.reset();
          this.showToast('Bez ijedne serije trening je zabeležen kao preskočen.');
          window.scrollTo({ top: 0 });
          return;
        }

        this.summary.set(result);
        this.serverSession.update((session) =>
          session ? { ...session, status: 'Completed' } : session,
        );
        this.completing.set(false);
        this.showToast('Trening završen');
        window.scrollTo({ top: 0 });
        this.refreshCorrection();
      },
      error: (err: unknown) => {
        this.completing.set(false);
        this.actionError.set(extractErrorMessage(err, 'Ne mogu da završim trening. Pokušaj ponovo.'));
      },
    });
  }

  // --- correcting a finished workout ----------------------------------------

  protected startCorrection(): void {
    this.actionError.set(null);
    this.correcting.set(true);
  }

  /**
   * Kraj ispravke. Ako ima nesačuvanih izmena i trening se preračunava, čuva ih; inače samo
   * zatvara režim (trening koji se ispravlja kao istorija nema šta da preračuna).
   */
  protected finishCorrection(): void {
    if (this.waiting().length > 0) {
      void this.queue.flush();
      return;
    }

    if (this.revising()) {
      return;
    }

    if (!this.savesCorrection() || !this.correction()?.revisionPending) {
      this.correcting.set(false);
      return;
    }

    this.revising.set(true);
    this.actionError.set(null);

    this.sessionService.revise(this.sessionId).subscribe({
      next: (result) => {
        this.revision.set(result);
        this.summary.set(result.result);
        this.serverSession.update((session) =>
          session?.correction
            ? { ...session, correction: { ...session.correction, revisionPending: false } }
            : session,
        );
        this.correcting.set(false);
        this.revising.set(false);
        this.showToast('Ispravka sačuvana');
        window.scrollTo({ top: 0 });
        this.refreshCorrection();
      },
      error: (err: unknown) => {
        this.revising.set(false);
        // Prozor se mogao zatvoriti u međuvremenu: ekran tada treba da pokaže zašto, a ne da
        // ponavlja dugme koje će svaki put pasti.
        this.refreshCorrection();
        this.actionError.set(
          err instanceof HttpErrorResponse && err.status === 409
            ? 'Ispravka više nije moguća: sledeći trening ovog dana je u međuvremenu počeo.'
            : extractErrorMessage(err, 'Ispravka nije sačuvana. Pokušaj ponovo.'),
        );
      },
    });
  }

  /**
   * Prozor ispravke se čita sa servera posle završetka i posle čuvanja: odgovor na završetak
   * ga ne nosi, a posle čuvanja se mogao promeniti.
   */
  private refreshCorrection(): void {
    this.sessionService.getById(this.sessionId).subscribe({
      next: (fresh) => {
        this.serverSession.update((session) =>
          session ? { ...session, correction: fresh.correction } : session,
        );
        if (fresh.correction && !fresh.correction.canCorrect) {
          this.correcting.set(false);
        }
      },
      error: () => undefined,
    });
  }

  // --- set logging ----------------------------------------------------------

  protected editingId(planId: string): string | null {
    return this.editingSetId()[planId] ?? null;
  }

  protected canSubmitSet(planId: string): boolean {
    return isLoggable(this.draftOf(planId)) && this.savingPlanId() !== planId;
  }

  protected submitSet(plan: ExercisePlanDto): void {
    if (!this.canSubmitSet(plan.id)) {
      return;
    }

    const draft = this.draftOf(plan.id);
    const request: AddSetLogRequest = {
      weightKg: draft.weightKg,
      reps: draft.reps,
      seconds: draft.seconds,
      rir: draft.isFailure ? 0 : draft.rir,
      isFailure: draft.isFailure,
    };
    const editingId = this.editingId(plan.id);

    if (editingId && this.queue.has(editingId)) {
      this.actionError.set(null);
      // Dugme odmah opet postaje „Dodaj seriju", pa bi drugi dodir upisao novu seriju.
      this.lastAddedAt.set(plan.id, Date.now());
      this.queue.edit(editingId, request);
      this.setEditing(plan.id, null);
      this.clearFailureDraft(plan.id);
      return;
    }

    if (editingId) {
      this.savingPlanId.set(plan.id);
      this.actionError.set(null);
      this.writeStarted();
      this.sessionService.updateSet(editingId, request).subscribe({
        next: (saved) => {
          this.replaceSet(plan.id, editingId, saved);
          this.setEditing(plan.id, null);
          this.savingPlanId.set(null);
          this.clearFailureDraft(plan.id);
          this.markPending();
          this.writeFinished();
        },
        error: (err: unknown) => {
          this.savingPlanId.set(null);
          this.writeFinished();
          this.actionError.set(extractErrorMessage(err, 'Izmena serije nije sačuvana.'));
        },
      });
      return;
    }

    const now = Date.now();
    if (now - (this.lastAddedAt.get(plan.id) ?? 0) < DOUBLE_TAP_MS) {
      return;
    }
    this.lastAddedAt.set(plan.id, now);

    // Serija se prvo zapiše na telefonu, pa šalje: bez veze ostaje na ekranu i odlazi kad se veza vrati.
    this.actionError.set(null);
    const queued = this.queue.add({
      ...request,
      sessionId: this.serverSession()?.id ?? this.sessionId,
      planId: plan.id,
      exerciseId: plan.exerciseId,
      dayLabel: this.session()?.dayLabel ?? '',
      exerciseName: plan.exerciseName,
      bodyweightLoadKg: plan.bodyweightLoadKg,
    });
    if (!queued) {
      this.actionError.set('Serija nije upisana: prijavi se ponovo.');
      return;
    }

    // Poslednja propisana serija vraća ekran na tekuću vežbu: ova se skuplja i otvara se sledeća. Serija
    // preko predloga ne: ko radi dodatnu, ostaje na istoj vežbi. Ni ispravka završenog treninga: tamo
    // tekuće vežbe nema, pa bi se samo skupila kartica na kojoj se ispravlja (pregled #184).
    if (this.isInProgress() && plan.setLogs.length + 1 === plan.targetSets) {
      this.chosenOpen.set(undefined);
    }

    // Pauza počinje kad je serija odrađena, ne kad server odgovori. Ne počinje dok se ispravlja
    // završen trening: tada se ne radi, nego se prepisuje ono što je već bilo.
    if (this.isInProgress()) {
      this.restTimer.start();
    }

    this.clearFailureDraft(plan.id);
  }

  protected editSet(plan: ExercisePlanDto, set: SetLogDto): void {
    // Odbijena serija može da čeka u jedinici koju plan više ne traži (upisana starom verzijom aplikacije).
    // Unos kreće u jedinici plana, inače bi server odbio i ispravku i svaku sledeću seriju.
    const values =
      plan.secondsMin != null
        ? { reps: 0, seconds: set.seconds ?? plan.secondsMin, rir: 0, isFailure: false }
        : { reps: set.reps, seconds: null, rir: set.rir, isFailure: set.isFailure };
    this.patchDraft(plan.id, { weightKg: set.weightKg, ...values });
    this.setEditing(plan.id, set.id);
  }

  protected cancelEdit(planId: string): void {
    this.setEditing(planId, null);
    this.clearFailureDraft(planId);
  }

  protected deleteSet(planId: string, set: SetLogDto): void {
    const queued = this.queue.has(set.id);
    if (queued) {
      this.queue.remove(set.id);
    } else {
      this.removeSet(planId, set.id);
    }
    if (this.editingId(planId) === set.id) {
      this.setEditing(planId, null);
      this.clearFailureDraft(planId);
    }

    // Obrisana kalibraciona serija je opet sledeća za upis, pa i kvačica mora da se vrati:
    // server sledeću seriju broji kao prvu, a ekran bi inače napisao „do otkaza" uz isključen
    // otkaz (pregled #110).
    const remaining = this.session()?.exercisePlans.find((plan) => plan.id === planId);
    if (remaining && isCalibrationEntry(remaining)) {
      this.patchDraft(planId, { isFailure: true });
    }

    if (queued) {
      return;
    }

    this.writeStarted();
    this.sessionService.deleteSet(set.id).subscribe({
      next: () => {
        this.markPending();
        this.writeFinished();
      },
      error: (err: unknown) => {
        // Only the set that was to be deleted goes back: the list may have gained others meanwhile.
        this.updatePlanSets(planId, (logs) =>
          logs.some((log) => log.id === set.id)
            ? logs
            : [...logs, set].sort((first, second) => first.setNumber - second.setNumber),
        );
        this.writeFinished();
        this.actionError.set(extractErrorMessage(err, 'Brisanje serije nije uspelo.'));
      },
    });
  }

  protected back(): void {
    void this.router.navigateByUrl('/workout');
  }

  // --- immutable helpers ----------------------------------------------------

  private setEditing(planId: string, setId: string | null): void {
    this.editingSetId.update((map) => ({ ...map, [planId]: setId }));
  }

  private replaceSet(planId: string, oldId: string, set: SetLogDto): void {
    this.updatePlanSets(planId, (logs) => logs.map((log) => (log.id === oldId ? set : log)));
  }

  private removeSet(planId: string, setId: string): void {
    this.updatePlanSets(planId, (logs) => logs.filter((log) => log.id !== setId));
  }

  /**
   * Izmena serije u završenom treningu znači da rezultat više ne opisuje njegove serije. Zove
   * se tek kad server potvrdi upis: neuspeo upis ne ostavlja oznaku koju server nema.
   */
  private markPending(): void {
    const session = this.serverSession();
    // Pita se trening, a ne režim ekrana: serija koja je čekala na telefonu stiže i kad ispravka nije otvorena,
    // a server je tada ipak pamti kao nesačuvanu.
    if (session?.status !== 'Completed' || session.correction?.mode !== 'Recalculate') {
      return;
    }

    this.serverSession.set({ ...session, correction: { ...session.correction, revisionPending: true } });
    if (session.correction.canCorrect) {
      this.correcting.set(true);
    }
  }

  private writeStarted(): void {
    this.writesInFlight.update((count) => count + 1);
  }

  private writeFinished(): void {
    this.writesInFlight.update((count) => Math.max(0, count - 1));
  }

  private updatePlanSets(planId: string, updater: (logs: SetLogDto[]) => SetLogDto[]): void {
    this.serverSession.update((session) => {
      if (!session) {
        return session;
      }
      return {
        ...session,
        exercisePlans: session.exercisePlans.map((plan) =>
          plan.id === planId ? { ...plan, setLogs: updater(plan.setLogs) } : plan,
        ),
      };
    });
  }

  private showToast(message: string): void {
    this.toast.set(message);
    setTimeout(() => this.toast.set(null), 3200);
  }
}
