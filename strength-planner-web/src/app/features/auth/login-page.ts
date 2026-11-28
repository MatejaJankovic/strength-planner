import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { AuthService } from '../../core/auth/auth.service';
import { EMAIL_NOT_CONFIRMED_CODE } from '../../core/models/auth.models';

@Component({
  selector: 'app-login-page',
  imports: [ReactiveFormsModule, RouterLink, MatIconModule],
  templateUrl: './login-page.html',
  styleUrl: './login-page.scss',
})
export class LoginPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly showPassword = signal(false);

  /** Link za zaboravljenu lozinku postoji samo kada server šalje poštu. */
  protected readonly emailEnabled = signal(false);

  /** Adresa nepotvrđenog naloga koji se upravo prijavljivao; nudi ponovno slanje linka. */
  protected readonly unconfirmed = signal<string | null>(null);
  protected readonly resent = signal(false);

  constructor() {
    // Bez odgovora ekran radi kao i bez pošte.
    this.auth.options().subscribe({
      next: (options) => this.emailEnabled.set(options.emailEnabled),
      error: () => undefined,
    });
  }

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  protected togglePassword(): void {
    this.showPassword.update((value) => !value);
  }

  protected submit(): void {
    if (this.submitting()) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.error.set(null);
    this.unconfirmed.set(null);
    this.resent.set(false);
    const credentials = this.form.getRawValue();

    this.auth.login(credentials).subscribe({
      next: () => {
        const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
        void this.router.navigateByUrl(returnUrl || '/workout');
      },
      error: (err: unknown) => {
        this.submitting.set(false);
        if (err instanceof HttpErrorResponse && err.error?.code === EMAIL_NOT_CONFIRMED_CODE) {
          this.unconfirmed.set(credentials.email);
          this.error.set(extractErrorMessage(err, 'Potvrdi email adresu, pa se prijavi.'));
          return;
        }
        if (err instanceof HttpErrorResponse && (err.status === 401 || err.status === 400)) {
          this.error.set('Pogrešan email ili lozinka.');
          return;
        }
        this.error.set(
          extractErrorMessage(err, 'Prijava trenutno nije moguća. Pokušaj ponovo za koji trenutak.'),
        );
      },
    });
  }

  protected resendConfirmation(): void {
    const email = this.unconfirmed();
    if (!email) {
      return;
    }

    this.auth.resendConfirmation(email).subscribe({
      next: () => this.resent.set(true),
      error: (err: unknown) =>
        this.error.set(extractErrorMessage(err, 'Poruka nije zatražena. Pokušaj ponovo.')),
    });
  }
}
