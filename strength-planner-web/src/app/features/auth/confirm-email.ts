import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { AuthService } from '../../core/auth/auth.service';
import { mailLinkFromAddress } from './mail-link';

/**
 * Otvara se linkom iz poruke za potvrdu adrese. Potvrda traži dodir na dugme: programi koji pregledaju
 * poštu otvaraju linkove sami, pa bi potvrda pri otvaranju potvrđivala i adrese koje niko nije hteo.
 */
@Component({
  selector: 'app-confirm-email',
  imports: [RouterLink, MatIconModule],
  templateUrl: './confirm-email.html',
  styleUrl: './auth-page.scss',
})
export class ConfirmEmail {
  private readonly auth = inject(AuthService);

  protected readonly link = mailLinkFromAddress('/confirm-email');
  protected readonly submitting = signal(false);
  protected readonly done = signal(false);
  protected readonly error = signal<string | null>(null);

  protected confirm(): void {
    const link = this.link();
    if (!link || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.error.set(null);

    this.auth.confirmEmail(link).subscribe({
      next: () => {
        this.submitting.set(false);
        this.done.set(true);
      },
      error: (err: unknown) => {
        this.submitting.set(false);
        this.error.set(extractErrorMessage(err, 'Adresa nije potvrđena. Pokušaj ponovo.'));
      },
    });
  }
}
