import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { CompleteSessionResultDto, CompletedExerciseSummaryDto } from '../../core/models/training.models';
import { StatChip, StatChipTone } from '../../shared/components/stat-chip/stat-chip';
import { Term } from '../../shared/components/term/term';
import { goalGenitive } from '../../core/models/goal';
import { workoutDayName } from '../../shared/domain-labels';
import { DecimalLabelPipe } from '../../shared/number-pipes';
import { adjustmentCause } from './adjustment-cause';
import { LoadFloorNote, loadFloorNote } from './load-floor-note';
import { nextWeightLabel, nextWeightTone } from './next-weight-label';
import { announcedDeloadWeek, durationLabel, recordDropReason, tonnageChange, totalsLabel } from './workout-totals';

/**
 * „Trening završen": šta je završetak treninga promenio. Izdvojeno iz ekrana treninga da bi
 * taj ekran ostao ispod tvrde granice veličine stila (`anyComponentStyle`, 8 kB), a rezime
 * ima svoj stil i svoje pomoćne funkcije.
 */
@Component({
  selector: 'app-completion-summary',
  imports: [DecimalLabelPipe, MatIconModule, StatChip, Term],
  templateUrl: './completion-summary.html',
  styleUrl: './completion-summary.scss',
})
export class CompletionSummary {
  readonly outcome = input.required<CompleteSessionResultDto>();

  /** Naslov: „Trening završen“, ili „Ispravka sačuvana“ kad se rezime čita posle ispravke. */
  readonly title = input('Trening završen');

  /** Oznaka „Sledeće": predlog i razlika prema podignutoj težini. */
  protected nextWeight(summary: CompletedExerciseSummaryDto): string {
    return nextWeightLabel(summary);
  }

  protected nextWeightTone(summary: CompletedExerciseSummaryDto): StatChipTone {
    return nextWeightTone(summary);
  }

  /**
   * Zašto rezime kaže da sledeći put nema kilograma više (vidi load-floor-note.ts).
   * Server u oba slučaja vraća istu zastavicu, a uzrok se čita iz dela telesne mase.
   */
  protected floorNote(summary: CompletedExerciseSummaryDto): LoadFloorNote | null {
    return loadFloorNote(summary);
  }

  protected readonly durationLabel = durationLabel;
  /** Šta od oznaka stoji na spisku, da se objašnjava samo to. */
  protected readonly hasEstimate = computed(() => this.outcome().exercises.some((exercise) => exercise.e1Rm != null));
  protected readonly hasBodyMass = computed(() =>
    this.outcome().exercises.some((exercise) => exercise.isBodyweight && exercise.nextWeightKg != null),
  );

  protected readonly totalsLabel = totalsLabel;
  protected readonly workoutDayName = workoutDayName;
  protected readonly tonnageChange = tonnageChange;
  protected readonly announcedDeloadWeek = announcedDeloadWeek;
  protected readonly recordDropReason = recordDropReason;

  /** Oznaka uz pomeren predlog serija: mišić, i "pun trening" kad ga je spustila granica. */
  protected readonly adjustmentCause = adjustmentCause;

  /** Cilj sledećeg bloka u rečenici o njemu. */
  protected readonly goalGenitive = goalGenitive;
}
