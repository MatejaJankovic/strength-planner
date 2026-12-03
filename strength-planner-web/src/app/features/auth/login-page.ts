import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { AuthService } from '../../core/auth/auth.service';
import { PasskeyAbandoned, PasskeyCancelled, PasskeyService } from '../../core/auth/passkey.service';
import { MAIL_COOLDOWN_MINUTES, MAIL_PER_HOUR } from '../../core/models/auth.models';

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
  private readonly passkeys = inject(PasskeyService);

  /** Dugme za otisak postoji kada ga i server i pregledač podržavaju. */
  protected readonly passkeysOffered = signal(false);
  protected readonly passkeyWaiting = signal(false);
  /** Uređaj nije odgovorio; kaže se mirno, jer se zatvoren upit ne razlikuje od odbijenog. */
  protected readonly passkeyUnanswered = signal(false);
  private passkeyAttempt: AbortController | null = null;

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly showPassword = signal(false);

  /** Link za zaboravljenu lozinku postoji samo kada server šalje poštu. */
  protected readonly emailEnabled = signal(false);

  /**
   * Adresa sa kojom prijava nije uspela, kada server šalje poštu. Server namerno ne kaže da li nalog
   * čeka potvrdu, pa se pomoć oko potvrde nudi posle svake neuspele prijave.
   */
  protected readonly failedEmail = signal<string | null>(null);
  protected readonly resent = signal(false);
  protected readonly cooldownMinutes = MAIL_COOLDOWN_MINUTES;
  protected readonly messagesPerHour = MAIL_PER_HOUR;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.passkeyAttempt?.abort());

    // Bez odgovora ekran radi kao i bez pošte.
    this.auth.options().subscribe({
      next: (options) => {
        this.emailEnabled.set(options.emailEnabled);
        this.passkeysOffered.set(options.passkeysEnabled === true && this.passkeys.supported());
      },
      error: () => undefined,
    });
  }

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  protected async signInWithPasskey(): Promise<void> {
    if (this.submitting() || this.passkeyWaiting()) {
      return;
    }

    const attempt = new AbortController();
    this.passkeyAttempt = attempt;
    this.passkeyWaiting.set(true);
    this.passkeyUnanswered.set(false);
    this.error.set(null);
    try {
      await this.passkeys.signIn(attempt.signal);
      if (!attempt.signal.aborted) {
        this.goOn();
      }
    } catch (error) {
      if (error instanceof PasskeyCancelled) {
        this.passkeyUnanswered.set(true);
      } else if (!(error instanceof PasskeyAbandoned) && !attempt.signal.aborted) {
        this.error.set(extractErrorMessage(error, 'Prijava otiskom nije uspela. Prijavi se lozinkom.'));
      }
    } finally {
      this.passkeyWaiting.set(false);
    }
  }

  protected togglePassword(): void {
    this.showPassword.update((value) => !value);
  }

  protected submit(): void {
    if (this.submitting()) {
      return;
    }

    // Lozinka ima prednost nad upitom koji još čeka na uređaju.
    this.passkeyAttempt?.abort();
    this.passkeyUnanswered.set(false);

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.error.set(null);
    this.failedEmail.set(null);
    this.resent.set(false);
    const credentials = this.form.getRawValue();

    this.auth.login(credentials).subscribe({
      next: () => {
        this.goOn();
      },
      error: (err: unknown) => {
        this.submitting.set(false);
        if (err instanceof HttpErrorResponse && (err.status === 401 || err.status === 400)) {
          this.error.set('Pogrešan email ili lozinka.');
          this.failedEmail.set(this.emailEnabled() ? credentials.email : null);
          return;
        }
        this.error.set(
          extractErrorMessage(err, 'Prijava trenutno nije moguća. Pokušaj ponovo za koji trenutak.'),
        );
      },
    });
  }

  protected resendConfirmation(): void {
    const email = this.failedEmail();
    if (!email) {
      return;
    }

    this.auth.resendConfirmation(email).subscribe({
      next: () => this.resent.set(true),
      error: (err: unknown) =>
        this.error.set(extractErrorMessage(err, 'Poruka nije zatražena. Pokušaj ponovo.')),
    });
  }

  private goOn(): void {
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    void this.router.navigateByUrl(returnUrl || '/workout');
  }
}
