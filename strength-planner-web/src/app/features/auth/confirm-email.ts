import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { AuthService } from '../../core/auth/auth.service';
import { PASSWORD_MAX_LENGTH } from '../../core/models/auth.models';
import { mailLinkFromAddress } from './mail-link';

/**
 * Otvara se linkom iz poruke za potvrdu adrese. Potvrda traži lozinku naloga: link sam ne sme ništa da
 * uključi, jer ga otvaraju i programi koji pregledaju poštu, a neko je mogao da napravi nalog sa tuđom
 * adresom. Posle potvrde se odmah prijavljuje i vodi na unos maksimuma, poslednji korak registracije.
 */
@Component({
  selector: 'app-confirm-email',
  imports: [ReactiveFormsModule, RouterLink, MatIconModule],
  templateUrl: './confirm-email.html',
  styleUrl: './auth-page.scss',
})
export class ConfirmEmail {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);

  protected readonly link = mailLinkFromAddress('/confirm-email');
  protected readonly submitting = signal(false);
  /** Adresa je potvrđena, ali prijava posle toga nije uspela: ostaje ručna prijava. */
  protected readonly confirmed = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    password: ['', [Validators.required, Validators.maxLength(PASSWORD_MAX_LENGTH)]],
  });

  protected confirm(): void {
    const link = this.link();
    if (!link || this.submitting()) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.error.set(null);
    const password = this.form.controls.password.value;

    this.auth.confirmEmail({ ...link, password }).subscribe({
      next: ({ email }) => this.signIn(email, password),
      error: (err: unknown) => {
        this.submitting.set(false);
        this.error.set(extractErrorMessage(err, 'Adresa nije potvrđena. Pokušaj ponovo.'));
      },
    });
  }

  private signIn(email: string, password: string): void {
    this.auth.login({ email, password }).subscribe({
      next: () => void this.router.navigate(['/onboarding'], { queryParams: { wizard: 1 } }),
      error: () => {
        this.submitting.set(false);
        this.confirmed.set(true);
      },
    });
  }
}
