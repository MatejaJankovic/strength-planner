import { Component, computed, inject, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { QueuedSet } from '../../../core/sets/queued-set';
import { SetQueue } from '../../../core/sets/set-queue.service';
import { amountLabel } from '../../amount-label';
import { formatKg } from '../../decimal';
import { workoutDayName } from '../../domain-labels';

/**
 * Says on every screen that sets wait on the phone. It is also the only place a waiting set can be seen once the
 * card it was logged on is gone, so the sets can be listed, sent again or thrown away from here.
 */
@Component({
  selector: 'app-sync-status',
  imports: [MatIconModule],
  templateUrl: './sync-status.html',
  styleUrl: './sync-status.scss',
})
export class SyncStatus {
  private readonly queue = inject(SetQueue);

  protected readonly items = this.queue.items;
  protected readonly unsaved = this.queue.unsaved;
  protected readonly sending = this.queue.sending;
  protected readonly refused = computed(() => this.items().filter((set) => set.status === 'rejected').length);
  protected readonly open = signal(false);

  protected describe(set: QueuedSet): string {
    // Vežba na vreme bez tereta nema šta da napiše ispred trajanja.
    const load = set.seconds != null && set.weightKg === 0 ? '' : `${formatKg(set.weightKg)} kg × `;
    const what = `${workoutDayName(set.dayLabel)} · ${set.exerciseName}: ${load}${amountLabel(set)}`;
    return set.deleted ? `${what} (brisanje)` : what;
  }

  protected send(): void {
    void this.queue.flush();
  }

  protected retry(id: string): void {
    this.queue.retry(id);
  }

  protected discard(id: string): void {
    this.queue.discard(id);
  }
}
