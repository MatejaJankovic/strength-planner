import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, forkJoin, map, of, startWith, switchMap } from 'rxjs';
import { AnalyticsService } from '../../core/api/analytics.service';
import { ExerciseService } from '../../core/api/exercise.service';
import { extractErrorMessage } from '../../core/api/http-error';
import { E1rmExerciseDto, E1rmPointDto } from '../../core/models/analytics.models';
import { TIMED } from '../../shared/amount-label';
import { Term } from '../../shared/components/term/term';
import { LineChart } from '../../shared/components/line-chart/line-chart';
import { shortDate } from '../../shared/day-label';
import { DecimalLabelPipe } from '../../shared/number-pipes';

type TrendState =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; points: E1rmPointDto[] };

@Component({
  selector: 'app-e1rm-trend',
  imports: [DecimalLabelPipe, LineChart, Term],
  templateUrl: './e1rm-trend.html',
  styleUrl: './e1rm-trend.scss',
})
export class E1rmTrend {
  private readonly exerciseService = inject(ExerciseService);
  private readonly analyticsService = inject(AnalyticsService);

  /** Vežbe čiji trend ima šta da pokaže, od poslednje rađene. */
  protected readonly recorded = signal<E1rmExerciseDto[]>([]);

  /** Ostale, da se vidi zašto nemaju trend. Bez vežbi na vreme (nemaju maksimum) i bez arhiviranih. */
  protected readonly unrecorded = computed(() => {
    const recorded = new Set(this.recorded().map((exercise) => exercise.exerciseId));
    return this.exerciseService
      .exercises()
      .filter((exercise) => !recorded.has(exercise.id) && exercise.type !== TIMED && !exercise.isArchived);
  });
  protected readonly loadingExercises = signal(true);
  protected readonly exercisesError = signal<string | null>(null);
  protected readonly selectedId = signal<string>('');

  private readonly state = toSignal(
    toObservable(this.selectedId).pipe(
      switchMap((id) => {
        if (!id) {
          return of<TrendState>({ status: 'ready', points: [] });
        }
        return this.analyticsService.e1rmTrend(id).pipe(
          map((points): TrendState => ({ status: 'ready', points })),
          startWith<TrendState>({ status: 'loading' }),
          catchError((err: unknown) =>
            of<TrendState>({
              status: 'error',
              message: extractErrorMessage(err, 'Ne mogu da učitam trend. Pokušaj ponovo.'),
            }),
          ),
        );
      }),
    ),
    { initialValue: { status: 'loading' } as TrendState },
  );

  private readonly points = computed<E1rmPointDto[]>(() => {
    const s = this.state();
    return s.status === 'ready' ? s.points : [];
  });

  protected readonly loading = computed(() => this.state().status === 'loading');
  protected readonly error = computed(() => {
    const s = this.state();
    return s.status === 'error' ? s.message : null;
  });

  /** Godina se piše tek kad istorija pređe granicu godine: tada bi dve tačke mogle da imaju isti dan. */
  protected readonly labels = computed(() => {
    const days = this.points().map((point) => new Date(point.recordedAt));
    const withYear = new Set(days.map((day) => day.getFullYear())).size > 1;
    return days.map((day) => shortDate(day, withYear));
  });
  protected readonly values = computed(() => this.points().map((p) => Number(p.valueKg)));
  protected readonly hasData = computed(() => this.values().length > 0);

  protected readonly last = computed(() => this.values().at(-1) ?? null);
  protected readonly lastIsTyped = computed(() => this.points().at(-1)?.isTyped ?? false);
  protected readonly delta = computed(() => {
    const values = this.values();
    if (values.length < 2) {
      return null;
    }
    return round1(values[values.length - 1] - values[0]);
  });

  protected readonly abs = Math.abs;

  constructor() {
    this.loadExercises();
  }

  protected loadExercises(): void {
    this.loadingExercises.set(true);
    this.exercisesError.set(null);

    forkJoin({
      recorded: this.analyticsService.e1rmExercises(),
      all: this.exerciseService.load(),
    }).subscribe({
      next: ({ recorded }) => {
        this.recorded.set(recorded);
        this.loadingExercises.set(false);
        if (!this.selectedId()) {
          this.selectedId.set(recorded[0]?.exerciseId ?? this.unrecorded()[0]?.id ?? '');
        }
      },
      error: (err: unknown) => {
        this.loadingExercises.set(false);
        this.exercisesError.set(
          extractErrorMessage(err, 'Ne mogu da učitam vežbe. Pokušaj ponovo.'),
        );
      },
    });
  }

  protected select(id: string): void {
    this.selectedId.set(id);
  }
}

function round1(value: number): number {
  return Math.round(value * 10) / 10;
}
