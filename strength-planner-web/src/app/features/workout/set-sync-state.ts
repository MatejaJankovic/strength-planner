import { Component, computed, inject, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { SERVER_ERRORS_BEFORE_DISCARD, SetQueue } from '../../core/sets/set-queue.service';

/**
 * Under a set that the server does not have yet: that it waits, or why it was refused and what can be done.
 * Nothing for a set the server has.
 */
@Component({
  selector: 'app-set-sync-state',
  imports: [MatIconModule],
  templateUrl: './set-sync-state.html',
  styleUrl: './set-sync-state.scss',
})
export class SetSyncState {
  readonly setId = input.required<string>();

  private readonly queue = inject(SetQueue);

  protected readonly waiting = computed(() => this.queue.items().find((set) => set.id === this.setId()) ?? null);
  /** A server that keeps failing on one set would hold back all the others; it may then be given up. */
  protected readonly stuck = computed(() => (this.waiting()?.serverErrors ?? 0) >= SERVER_ERRORS_BEFORE_DISCARD);

  protected retry(): void {
    this.queue.retry(this.setId());
  }

  protected discard(): void {
    this.queue.discard(this.setId());
  }
}
