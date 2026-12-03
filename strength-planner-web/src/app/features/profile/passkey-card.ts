import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import {
  PasskeyAbandoned,
  PasskeyAlreadyAdded,
  PasskeyCancelled,
  PasskeyService,
} from '../../core/auth/passkey.service';
import { PASSKEY_NAME_MAX_LENGTH, PasskeyDto } from '../../core/models/auth.models';

/** The settings card for signing in with a fingerprint or face: the devices of the account, adding and removing. */
@Component({
  selector: 'app-passkey-card',
  imports: [DatePipe, ReactiveFormsModule, MatIconModule],
  templateUrl: './passkey-card.html',
  styleUrl: './passkey-card.scss',
})
export class PasskeyCard {
  private readonly passkeys = inject(PasskeyService);
  private readonly fb = inject(FormBuilder);

  protected readonly supported = this.passkeys.supported();
  protected readonly nameMaxLength = PASSKEY_NAME_MAX_LENGTH;

  protected readonly devices = signal<PasskeyDto[] | null>(null);
  protected readonly adding = signal(false);
  protected readonly removing = signal<string | null>(null);
  /** The device whose removal waits for a second tap. */
  protected readonly confirming = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly message = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: [deviceName(), [Validators.maxLength(PASSKEY_NAME_MAX_LENGTH)]],
    currentPassword: ['', [Validators.required]],
  });

  private attempt: AbortController | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.attempt?.abort());
    this.load();
  }

  protected async add(): Promise<void> {
    if (this.adding()) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.adding.set(true);
    this.error.set(null);
    this.message.set(null);
    try {
      const { currentPassword, name } = this.form.getRawValue();
      this.attempt = new AbortController();
      await this.passkeys.add(currentPassword, name.trim(), this.attempt.signal);
      // Lozinka ne sme da ostane u formi.
      this.form.controls.currentPassword.reset();
      this.message.set('Dodato. Sledeći put se prijavi otiskom ili licem.');
      this.load();
    } catch (error) {
      if (error instanceof PasskeyAlreadyAdded) {
        this.error.set('Ovaj uređaj je već dodat.');
      } else if (error instanceof PasskeyCancelled) {
        this.message.set('Uređaj nije potvrdio, pa ništa nije dodato.');
      } else if (!(error instanceof PasskeyAbandoned)) {
        this.error.set(extractErrorMessage(error, 'Uređaj nije dodat. Pokušaj ponovo.'));
      }
    } finally {
      this.adding.set(false);
    }
  }

  protected remove(device: PasskeyDto): void {
    if (this.confirming() !== device.id) {
      this.confirming.set(device.id);
      return;
    }

    this.removing.set(device.id);
    this.error.set(null);
    this.message.set(null);
    this.passkeys.remove(device.id).subscribe({
      next: () => {
        this.removing.set(null);
        this.confirming.set(null);
        this.message.set(
          'Obrisano. Sačuvani otisak možeš da ukloniš i u podešavanjima telefona; ovde više ne radi.',
        );
        this.load();
      },
      error: (error: unknown) => {
        this.removing.set(null);
        this.confirming.set(null);
        // Obrisan u međuvremenu (drugi tab, drugi uređaj): to je ono što se tražilo.
        if (error instanceof HttpErrorResponse && error.status === 404) {
          this.message.set('Uređaj je već obrisan.');
        } else {
          this.error.set('Uređaj nije obrisan. Pokušaj ponovo.');
        }
        this.load();
      },
    });
  }

  private load(): void {
    this.passkeys.list().subscribe({
      next: (devices) => this.devices.set(devices),
      error: (error: unknown) =>
        this.error.set(extractErrorMessage(error, 'Spisak uređaja nije učitan.')),
    });
  }
}

/** A starting name for the device, from what the browser says it runs on; the lifter may change it. */
function deviceName(): string {
  const agent = globalThis.navigator?.userAgent ?? '';
  if (/iPhone/.test(agent)) {
    return 'iPhone';
  }
  if (/iPad/.test(agent)) {
    return 'iPad';
  }
  return /Android/.test(agent) ? 'Android telefon' : 'Računar';
}
