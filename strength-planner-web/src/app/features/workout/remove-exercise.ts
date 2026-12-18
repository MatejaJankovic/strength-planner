import { Component, ElementRef, Injector, afterNextRender, inject, input, output, signal, viewChild } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { SessionService } from '../../core/api/session.service';
import { WorkoutSessionDto } from '../../core/models/training.models';
import { blockEditError } from './block-edit-error';

/**
 * Uklanjanje vežbe iz dana bloka koji već teče: iz ovog i iz svakog sledećeg treninga istog dana koji još
 * čeka, do kraja bloka. Traži potvrdu, jer se vraća samo dodavanjem vežbe iznova, a serije koje su već
 * upisane ne mogu da ostanu bez vežbe: server ih ne dozvoljava.
 */
@Component({
  selector: 'app-remove-exercise',
  imports: [MatIconModule],
  templateUrl: './remove-exercise.html',
  styleUrl: './remove-exercise.scss',
})
export class RemoveExercise {
  private readonly sessions = inject(SessionService);
  private readonly injector = inject(Injector);
  private readonly hint = viewChild<ElementRef<HTMLElement>>('hint');

  readonly planId = input.required<string>();
  readonly exerciseName = input.required<string>();
  readonly removed = output<WorkoutSessionDto>();
  /**
   * Dugme „Ukloni vežbu“. Kartica vežbe ga ne crta: tamo se uklanjanje bira iz menija sa tri tačke, pa se
   * potvrda otvara spolja, kroz `ask()`.
   */
  readonly trigger = input(true);
  /** Lifter je odustao: ko je potvrdu otvorio spolja, vraća fokus. */
  readonly cancelled = output<void>();
  /** Uklanjanje nije uspelo; poruka stoji i ovde, a kartica je javlja ekranu kad je skupljena. */
  readonly failed = output<string>();

  protected readonly confirming = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  /**
   * Otvara potvrdu. Fokus ide na objašnjenje: dugme ili stavka menija koja je otvorila potvrdu više ne
   * postoji, a čitač ekrana treba da pročita šta „Ukloni do kraja bloka“ znači pre nego što ga ponudi.
   */
  ask(): void {
    this.confirming.set(true);
    this.error.set(null);
    afterNextRender(() => this.hint()?.nativeElement.focus(), { injector: this.injector });
  }

  /**
   * Zatvara potvrdu na koju lifter nije odgovorio, kad se kartica skupi: kao izbor zamene, ne čeka na
   * kartici koju lifter više ne gleda. Uklanjanje koje je već poslato čeka svoj odgovor.
   */
  dismiss(): void {
    if (!this.busy()) {
      this.confirming.set(false);
      this.error.set(null);
    }
  }

  protected cancel(): void {
    this.confirming.set(false);
    this.error.set(null);
    this.cancelled.emit();
  }

  protected confirm(): void {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);

    this.sessions.removeExercise(this.planId()).subscribe({
      next: (session) => {
        this.busy.set(false);
        this.confirming.set(false);
        this.removed.emit(session);
      },
      error: (err: unknown) => {
        this.busy.set(false);
        const message = blockEditError(err, 'Vežba nije uklonjena. Pokušaj ponovo.');
        this.error.set(message);
        this.failed.emit(message);
      },
    });
  }
}
