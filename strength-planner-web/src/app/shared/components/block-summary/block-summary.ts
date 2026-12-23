import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AnalyticsService } from '../../../core/api/analytics.service';
import { BlockSummaryDto } from '../../../core/models/analytics.models';
import { decimalLabel } from '../../decimal';
import { plural } from '../../plural';
import { tonnageLabel } from '../../tonnage';

/** Koliko vežbi i koliko rekorda se ispisuje pre dugmeta „Prikaži sve“. */
const ROWS_SHOWN = 5;

/**
 * Šta je blok doneo (izveštaj o testiranju: posle poslednjeg treninga ostaje samo spisak završenih nedelja).
 * Stoji na ekranu Trening kad je blok gotov, i u pregledu završenog bloka na strani Plan.
 */
@Component({
  selector: 'app-block-summary',
  imports: [MatIconModule],
  templateUrl: './block-summary.html',
  styleUrl: './block-summary.scss',
})
export class BlockSummary {
  private readonly analytics = inject(AnalyticsService);

  readonly mesocycleId = input.required<string>();
  readonly title = input('Blok je završen');

  /** Rezime je stigao, ili nije mogao da se učita (`null`): ko ga prikazuje, tek tada zna šta sledi. */
  readonly settled = output<BlockSummaryDto | null>();

  protected readonly summary = signal<BlockSummaryDto | null>(null);
  protected readonly failed = signal(false);
  protected readonly showAll = signal(false);
  protected readonly showAllRecords = signal(false);

  protected readonly exercises = computed(() => {
    const all = this.summary()?.exercises ?? [];
    return this.showAll() ? all : all.slice(0, ROWS_SHOWN);
  });
  protected readonly records = computed(() => {
    const all = this.summary()?.records ?? [];
    return this.showAllRecords() ? all : all.slice(0, ROWS_SHOWN);
  });
  protected readonly rowsShown = ROWS_SHOWN;
  protected readonly improved = computed(
    () => this.summary()?.exercises.filter((exercise) => exercise.changePercent > 0).length ?? 0,
  );

  /** „15 od 16 treninga, 1 preskočen". */
  protected readonly workouts = computed(() => {
    const block = this.summary();
    if (!block) {
      return '';
    }

    const done = `${block.completedSessions} od ${block.totalSessions} treninga`;
    const skipped = block.skippedSessions;
    return skipped > 0 ? `${done}, ${skipped} ${plural(skipped, 'preskočen', 'preskočena', 'preskočenih')}` : done;
  });

  protected readonly sets = computed(() => {
    const count = this.summary()?.setCount ?? 0;
    return `${count} ${plural(count, 'serija', 'serije', 'serija')}`;
  });

  protected readonly decimalLabel = decimalLabel;
  protected readonly tonnageLabel = tonnageLabel;

  constructor() {
    effect(() => {
      this.mesocycleId();
      untracked(() => this.load());
    });
  }

  protected load(): void {
    const id = this.mesocycleId();
    this.summary.set(null);
    this.failed.set(false);
    this.showAll.set(false);
    this.showAllRecords.set(false);

    this.analytics.blockSummary(id).subscribe({
      next: (summary) => {
        // Odgovor za blok koji se više ne gleda.
        if (this.mesocycleId() !== id) {
          return;
        }
        this.summary.set(summary);
        this.settled.emit(summary);
      },
      error: () => {
        if (this.mesocycleId() !== id) {
          return;
        }
        this.failed.set(true);
        this.settled.emit(null);
      },
    });
  }

  /** „+6,3%", „−5%", „0%". */
  protected change(percent: number): string {
    const sign = percent > 0 ? '+' : percent < 0 ? '−' : '';
    return `${sign}${decimalLabel(Math.abs(percent))}%`;
  }
}
