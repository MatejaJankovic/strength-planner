import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { MesocycleService } from '../../core/api/mesocycle.service';
import { OneRepMaxService } from '../../core/api/one-rep-max.service';
import { BlockSummaryDto } from '../../core/models/analytics.models';
import { goalLabel } from '../../core/models/goal';
import { WorkoutSessionDto } from '../../core/models/training.models';
import { StatChip, StatChipTone } from '../../shared/components/stat-chip/stat-chip';
import { BlockSummary } from '../../shared/components/block-summary/block-summary';
import { EmptyState } from '../../shared/components/empty-state/empty-state';
import { Loading } from '../../shared/components/loading/loading';
import { weeksLabel } from '../../shared/stale-max-age';
import { StaleMaxExercise, staleMaxExercises } from './stale-max-exercises';

interface StatusMeta {
  label: string;
  tone: StatChipTone;
}

/** Koliko imena vežbi bez maksimuma se ispisuje pre nego što spisak pređe u broj. */
const MISSING_NAMES_SHOWN = 3;

@Component({
  selector: 'app-workout-dashboard',
  imports: [RouterLink, DatePipe, DecimalPipe, MatIconModule, StatChip, BlockSummary, EmptyState, Loading],
  templateUrl: './workout-dashboard.html',
  styleUrl: './workout-dashboard.scss',
})
export class WorkoutDashboard {
  private readonly mesocycleService = inject(MesocycleService);
  private readonly oneRepMaxService = inject(OneRepMaxService);
  private readonly router = inject(Router);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly mesocycle = this.mesocycleService.active;

  /**
   * Vežbe iz ovog bloka za koje ne postoji nijedan zapis maksimuma.
   *
   * Prvobitna zamisao je da sistem traži dopunu unosa kada za neku vežbu nema
   * procene 1RM. Do sada to nije tražio nigde — svaka takva vežba je tiho čekala da je
   * vežbač prvi put unese „po osećaju". To je legitiman put, ali je bio i jedini, i to
   * neizrečen.
   *
   * Pita se **spisak maksimuma**, a ne upisan cilj u planu. Cilj je prazan i kad maksimum
   * postoji ali ga blok još nije pokupio (npr. unet je posle generisanja), pa bi po njemu
   * ovde stajale i vežbe koje odgovor imaju. Prva verzija ovog spiska je baš tako izlistala
   * osamnaest vežbi, među njima i dve sa upisanim maksimumom.
   *
   * Vežbe koje diže sopstvena masa se ne broje — njima je nula dodatih tačan prvi propis,
   * a ne nepoznanica.
   */
  protected readonly exercisesWithoutMax = computed<string[]>(() => {
    const plan = this.mesocycle();
    if (!plan) {
      return [];
    }

    const known = new Set(this.oneRepMaxService.oneRepMaxes().map((item) => item.exerciseId));
    const names = new Map<string, string>();

    for (const week of plan.weeks) {
      for (const session of week.sessions) {
        for (const item of session.exercisePlans) {
          if (!item.isBodyweight && !known.has(item.exerciseId)) {
            names.set(item.exerciseId, item.exerciseName);
          }
        }
      }
    }

    return [...names.values()].sort((a, b) => a.localeCompare(b));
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
    void this.router.navigateByUrl('/onboarding');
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

  protected createNextPlan(): void {
    void this.router.navigate(['/plan'], { queryParams: { novi: 1 } });
  }

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);

    // Maksimumi se učitavaju uz plan: bez njih se ne zna za koju vežbu odgovor postoji, a
    // neuspeh tog čitanja ne sme da obori ekran — tada spisak ostaje prazan, što je tiše
    // nego lažna tvrdnja da maksimuma nema.
    this.oneRepMaxService.load().subscribe({ error: () => undefined });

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
