import { HttpErrorResponse } from '@angular/common/http';
import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  signal,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { MesocycleService } from '../../core/api/mesocycle.service';
import { OneRepMaxService } from '../../core/api/one-rep-max.service';
import { BlockSummaryDto } from '../../core/models/analytics.models';
import { goalLabel } from '../../core/models/goal';
import { TrainingWeekDto, WorkoutSessionDto } from '../../core/models/training.models';
import { Term } from '../../shared/components/term/term';
import { StatChip, StatChipTone } from '../../shared/components/stat-chip/stat-chip';
import { BlockSummary } from '../../shared/components/block-summary/block-summary';
import { EmptyState } from '../../shared/components/empty-state/empty-state';
import { Loading } from '../../shared/components/loading/loading';
import { calendarDateLabel, calendarDay, dayLabel } from '../../shared/day-label';
import { exercisesWithoutMax } from '../../shared/exercises-without-max';
import { localIsoDate } from '../../shared/local-date';
import { workoutDayName } from '../../shared/domain-labels';
import { DecimalLabelPipe } from '../../shared/number-pipes';
import { plural } from '../../shared/plural';
import { weeksLabel } from '../../shared/stale-max-age';
import { StaleMaxExercise, staleMaxExercises } from './stale-max-exercises';
import { OpenedWorkout, WorkoutListState } from './workout-list-state';

interface StatusMeta {
  label: string;
  tone: StatChipTone;
}

/** Koliko imena vežbi bez maksimuma se ispisuje pre nego što spisak pređe u broj. */
const MISSING_NAMES_SHOWN = 3;

@Component({
  selector: 'app-workout-dashboard',
  imports: [RouterLink, DecimalLabelPipe, MatIconModule, StatChip, BlockSummary, EmptyState, Loading, Term],
  templateUrl: './workout-dashboard.html',
  styleUrl: './workout-dashboard.scss',
})
export class WorkoutDashboard {
  private readonly mesocycleService = inject(MesocycleService);
  private readonly oneRepMaxService = inject(OneRepMaxService);
  private readonly router = inject(Router);
  private readonly listState = inject(WorkoutListState);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly mesocycle = this.mesocycleService.active;
  protected readonly calendarDateLabel = calendarDateLabel;
  protected readonly workoutDayName = workoutDayName;

  /** Tek kad maksimumi stignu zna se koja ih vežba nema. */
  private readonly maximaKnown = signal(false);
  /** Čitanje maksimuma je gotovo, uspelo ili ne, pa napomena iznad liste više ne može da iskoči. */
  private readonly maximaSettled = signal(false);

  /**
   * Vežbe iz ovog bloka bez ijednog zapisa maksimuma (`exercisesWithoutMax`). Prazno dok se maksimumi ne pročitaju:
   * ranije je spisak do tada nabrajao ceo blok, a kad čitanje ne uspe, tako i ostajao.
   */
  protected readonly exercisesWithoutMax = computed<string[]>(() => {
    const plan = this.mesocycle();
    return plan && this.maximaKnown()
      ? exercisesWithoutMax(plan, this.oneRepMaxService.oneRepMaxes()).map((exercise) => exercise.name)
      : [];
  });

  /**
   * Spisak se skraćuje. Nalog bez ijednog unetog maksimuma bi inače nabrojao ceo blok, a
   * zid od osamnaest imena ne govori više od broja.
   */
  protected readonly missingMaxSummary = computed<string>(() => {
    const names = this.exercisesWithoutMax();
    if (names.length <= MISSING_NAMES_SHOWN) {
      return names.join(', ');
    }

    return `${names.slice(0, MISSING_NAMES_SHOWN).join(', ')} i još ${names.length - MISSING_NAMES_SHOWN}`;
  });

  /** Vidi `staleMaxExercises`: samo vežbe čija opterećenja još stoje na starom maksimumu. */
  protected readonly exercisesWithStaleMax = computed<StaleMaxExercise[]>(() => {
    const plan = this.mesocycle();
    return plan ? staleMaxExercises(plan, this.oneRepMaxService.oneRepMaxes(), new Date()) : [];
  });

  protected readonly staleMaxSummary = computed<string>(() => {
    const entries = this.exercisesWithStaleMax().map(
      (entry) => `${entry.name} (star ${weeksLabel(entry.weeks)})`,
    );
    if (entries.length <= MISSING_NAMES_SHOWN) {
      return entries.join(', ');
    }

    return `${entries.slice(0, MISSING_NAMES_SHOWN).join(', ')} i još ${entries.length - MISSING_NAMES_SHOWN}`;
  });

  protected openOneRepMaxSetup(): void {
    void this.router.navigate(['/onboarding'], { queryParams: { posle: 'trening' } });
  }

  /**
   * Trening na koji tabla upućuje. Trening u toku ide prvi, gde god da je u bloku: ranije je
   * „Sledeći trening“ pokazivao raniji planiran, a započet trening iz kasnije nedelje nije bio
   * istaknut (G7). Bez treninga u toku, prvi nezavršen redom nedelja i dana.
   */
  protected readonly nextSessionId = computed<string | null>(() => {
    const sessions = this.mesocycle()?.weeks.flatMap((week) => week.sessions) ?? [];

    return (
      sessions.find((session) => session.status === 'InProgress')?.id ??
      sessions.find((session) => session.status === 'Planned')?.id ??
      null
    );
  });

  /** „Nastavi trening“ kad je istaknuti trening već započet, inače „Sledeći trening“. */
  protected readonly nextSessionLabel = computed(() => {
    const id = this.nextSessionId();
    const underway = this.mesocycle()
      ?.weeks.flatMap((week) => week.sessions)
      .some((session) => session.id === id && session.status === 'InProgress');

    return underway ? 'Nastavi trening' : 'Sledeći trening';
  });

  /** Nijedan trening bloka više ne čeka: ekran pokazuje šta je blok doneo i kuda dalje. */
  protected readonly blockFinished = computed(() => {
    const sessions = this.mesocycle()?.weeks.flatMap((week) => week.sessions) ?? [];
    return sessions.length > 0 && this.nextSessionId() === null;
  });

  /**
   * Šta sledi posle bloka: nov plan, ili sledeći blok istog plana koji još nije napravljen (server ga pravi čim se
   * otvori strana Plan). Zna se tek kad rezime stigne; bez njega se nudi nov plan.
   */
  protected readonly after = signal<'new-plan' | 'next-block' | null>(null);

  protected onSummary(summary: BlockSummaryDto | null): void {
    this.after.set(summary?.hasNextBlock ? 'next-block' : 'new-plan');
  }

  protected createPlan(): void {
    void this.router.navigate(['/plan'], { queryParams: { novi: 1 } });
  }

  protected readonly plural = plural;

  /** Dan treninga: kad je odrađen, a za ostale kad je po planu. Null za plan bez datuma. */
  protected sessionDay(session: WorkoutSessionDto): { label: string; isToday: boolean } | null {
    const day = session.doneAt ? new Date(session.doneAt) : session.date ? calendarDay(session.date) : null;
    return day ? { label: dayLabel(day), isToday: localIsoDate(day) === localIsoDate() } : null;
  }

  /** Nedelja u kojoj više ništa ne čeka se skuplja u jedan red, dok je vežbač ne otvori. */
  protected isWeekFinished(week: TrainingWeekDto): boolean {
    return week.sessions.length > 0 && week.sessions.every((session) => isSettled(session));
  }

  protected isWeekOpen(week: TrainingWeekDto): boolean {
    return !this.isWeekFinished(week) || this.listState.openWeeks().has(week.id);
  }

  protected toggleWeek(week: TrainingWeekDto): void {
    this.listState.toggleWeek(week.id);
  }

  /** „4 od 4 treninga“, a preskočeni se vide kao razlika. */
  protected weekCount(week: TrainingWeekDto): string {
    const done = week.sessions.filter((session) => session.status === 'Completed').length;
    return `${done} od ${week.sessions.length} treninga`;
  }

  protected rememberPlace(session: WorkoutSessionDto, link: HTMLElement): void {
    this.listState.remember({
      sessionId: session.id,
      top: link.getBoundingClientRect().top,
      blockFinished: this.blockFinished(),
    });
  }

  private readonly listShown = computed(() => !this.loading() && this.error() === null && this.mesocycle() !== null);

  /** Iznad liste više ništa ne može da iskoči ni da nestane, pa je njen položaj konačan. */
  private readonly settled = computed(
    () => this.maximaSettled() && (!this.blockFinished() || this.after() !== null),
  );

  constructor() {
    // Mesto važi samo za povratak sa baš tog treninga. Ko dođe sa druge strane, ili sa treninga koji je otvorio iz
    // istorije, počinje od vrha.
    const opened = this.listState.take();
    const cameFrom = this.router.currentNavigation()?.previousNavigation?.finalUrl?.toString();
    if (opened !== null && cameFrom === `/session/${opened.sessionId}`) {
      this.restorePlace(opened);
    }

    this.load();
  }

  /**
   * Vraća listu na mesto čim se pojavi, i još jednom kad stigne ono što stoji iznad nje (napomene, rezime bloka). Čim
   * vežbač sam dodirne ekran, drugog puta nema: na sporoj vezi bi mu inače strana pobegla pod prstom.
   */
  private restorePlace(place: OpenedWorkout): void {
    const userMoved = new AbortController();
    this.destroyRef.onDestroy(() => userMoved.abort());

    const restoring = effect(() => {
      if (!this.listShown()) {
        return;
      }

      const last = this.settled();
      if (userMoved.signal.aborted || place.blockFinished !== this.blockFinished()) {
        restoring.destroy();
        return;
      }

      afterNextRender(
        () => {
          this.returnTo(place);
          for (const event of ['pointerdown', 'touchmove', 'wheel', 'keydown']) {
            window.addEventListener(event, () => userMoved.abort(), { signal: userMoved.signal, passive: true });
          }
        },
        { injector: this.injector },
      );
      if (last) {
        restoring.destroy();
      }
    });
  }

  /**
   * Vraća trening sa kog se došlo na isto mesto na ekranu. Meri se od njega, a ne od vrha strane: iznad liste u
   * međuvremenu ume da nestane napomena ili da se skupi nedelja. Ako se baš njegova nedelja skupila, važi njen red.
   */
  private returnTo(place: OpenedWorkout): void {
    const page = this.host.nativeElement;
    const week = this.mesocycle()?.weeks.find((candidate) =>
      candidate.sessions.some((session) => session.id === place.sessionId),
    );
    const target =
      page.querySelector(`[data-session="${place.sessionId}"]`) ??
      page.querySelector(`[data-week="${week?.id}"]`);

    if (target) {
      window.scrollBy({ top: target.getBoundingClientRect().top - place.top, behavior: 'instant' });
    }
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.maximaSettled.set(false);

    // Maksimumi se učitavaju uz plan: bez njih se ne zna za koju vežbu odgovor postoji, a
    // neuspeh tog čitanja ne sme da obori ekran — tada spisak ostaje prazan, što je tiše
    // nego lažna tvrdnja da maksimuma nema.
    this.oneRepMaxService.load().subscribe({
      next: () => {
        this.maximaKnown.set(true);
        this.maximaSettled.set(true);
      },
      error: () => this.maximaSettled.set(true),
    });

    this.mesocycleService.loadActive().subscribe({
      next: () => this.loading.set(false),
      error: (err: unknown) => {
        this.loading.set(false);
        // 404 simply means "no active plan yet" — show the empty state, not an error.
        if (err instanceof HttpErrorResponse && err.status === 404) {
          return;
        }
        this.error.set(
          extractErrorMessage(err, 'Ne mogu da učitam plan. Proveri vezu i pokušaj ponovo.'),
        );
      },
    });
  }

  protected readonly goalLabel = goalLabel;

  protected statusMeta(status: WorkoutSessionDto['status']): StatusMeta {
    switch (status) {
      case 'Completed':
        return { label: 'Završeno', tone: 'optimal' };
      case 'InProgress':
        return { label: 'U toku', tone: 'accent' };
      case 'Skipped':
        return { label: 'Preskočeno', tone: 'below' };
      default:
        return { label: 'Planirano', tone: 'neutral' };
    }
  }

  /**
   * Prazno stanje vodi na dugoročni plan, jedino mesto sa kog trening nastaje.
   * Ekran „Trening" sam ništa ne pravi niti briše: mezociklus je blok plana, pa bi
   * prekid usred plana ostavio blok bez svog treninga.
   */
  protected openPlan(): void {
    void this.router.navigateByUrl('/plan');
  }
}

function isSettled(session: WorkoutSessionDto): boolean {
  return session.status === 'Completed' || session.status === 'Skipped';
}
