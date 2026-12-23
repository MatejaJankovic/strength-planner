import { Injectable, signal } from '@angular/core';

/** Trening iz liste koji je otvoren, i gde je na ekranu tada stajao. */
export interface OpenedWorkout {
  sessionId: string;
  /** Udaljenost od vrha ekrana u pikselima. */
  top: number;
  /** Da li je blok već bio završen; trening koji ga završi vraća na vrh, gde je rezime. */
  blockFinished: boolean;
}

/**
 * Šta lista treninga pamti dok je otvoren jedan trening: koje su završene nedelje rasklopljene i odakle se otišlo.
 * Ekran se pri povratku pravi iznova, pa to ne može da stoji u njemu.
 */
@Injectable({ providedIn: 'root' })
export class WorkoutListState {
  readonly openWeeks = signal<ReadonlySet<string>>(new Set());

  private opened: OpenedWorkout | null = null;

  toggleWeek(weekId: string): void {
    this.openWeeks.update((open) => {
      const next = new Set(open);
      if (!next.delete(weekId)) {
        next.add(weekId);
      }
      return next;
    });
  }

  remember(opened: OpenedWorkout): void {
    this.opened = opened;
  }

  /** Jednokratno: položaj važi samo za prvi povratak. */
  take(): OpenedWorkout | null {
    const opened = this.opened;
    this.opened = null;
    return opened;
  }
}
