import { HttpClient } from '@angular/common/http';
import { DOCUMENT, inject, Injectable } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { API_BASE_URL } from '../api/api-base';
import { AuthResponseDto, PasskeyDto, PasskeyOptionsDto } from '../models/auth.models';
import { AuthService } from './auth.service';
import { creationOptionsFromJson, credentialToJson, requestOptionsFromJson } from './webauthn-json';

/**
 * The device did not answer: the lifter closed its prompt, it timed out, or the browser refused to show it. Not an
 * alarm, but said, because a refusal looks the same as a closed prompt.
 */
export class PasskeyCancelled extends Error {}

/** The attempt was given up by the app itself, because the lifter went on to something else. Nothing to say. */
export class PasskeyAbandoned extends Error {}

/** The device already holds a passkey of this account. */
export class PasskeyAlreadyAdded extends Error {}

/**
 * Passkeys: signing in with the fingerprint or face check of the lifter's own device. The device keeps the private
 * key and does the check; the server only ever gets a signature.
 */
@Injectable({ providedIn: 'root' })
export class PasskeyService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = inject(API_BASE_URL);
  private readonly auth = inject(AuthService);
  private readonly window = inject(DOCUMENT).defaultView;

  /** Whether this browser can use passkeys at all; it needs a secure page. */
  supported(): boolean {
    return !!this.window && 'PublicKeyCredential' in this.window && !!this.window.navigator.credentials;
  }

  async signIn(signal?: AbortSignal): Promise<AuthResponseDto> {
    const options = await firstValueFrom(
      this.http.post<PasskeyOptionsDto>(`${this.apiUrl}/auth/passkeys/login-options`, {}),
    );
    const credential = await this.ask(
      () => this.credentials().get({ publicKey: requestOptionsFromJson(options.optionsJson), signal }),
      signal,
    );

    return firstValueFrom(
      this.auth.signInWithPasskey({ requestId: options.requestId, credentialJson: credentialToJson(credential) }),
    );
  }

  list(): Observable<PasskeyDto[]> {
    return this.http.get<PasskeyDto[]>(`${this.apiUrl}/auth/passkeys`);
  }

  async add(currentPassword: string, name: string, signal?: AbortSignal): Promise<PasskeyDto> {
    const options = await firstValueFrom(
      this.http.post<PasskeyOptionsDto>(`${this.apiUrl}/auth/passkeys/creation-options`, { currentPassword }),
    );
    const credential = await this.ask(
      () => this.credentials().create({ publicKey: creationOptionsFromJson(options.optionsJson), signal }),
      signal,
    );

    return firstValueFrom(
      this.http.post<PasskeyDto>(`${this.apiUrl}/auth/passkeys`, {
        requestId: options.requestId,
        credentialJson: credentialToJson(credential),
        name,
      }),
    );
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/auth/passkeys/${encodeURIComponent(id)}`);
  }

  private credentials(): CredentialsContainer {
    return this.window!.navigator.credentials;
  }

  private async ask(prompt: () => Promise<Credential | null>, signal?: AbortSignal): Promise<PublicKeyCredential> {
    // Given up while the challenge was on its way: no prompt for a screen the lifter has left.
    if (signal?.aborted) {
      throw new PasskeyAbandoned();
    }

    try {
      const credential = await prompt();
      if (signal?.aborted) {
        throw new PasskeyAbandoned();
      }
      if (!credential) {
        throw new PasskeyCancelled();
      }

      return credential as PublicKeyCredential;
    } catch (error) {
      if (signal?.aborted || error instanceof PasskeyAbandoned) {
        throw new PasskeyAbandoned();
      }
      if (error instanceof PasskeyCancelled) {
        throw error;
      }

      const name = (error as { name?: string }).name;
      if (name === 'NotAllowedError' || name === 'AbortError') {
        throw new PasskeyCancelled();
      }

      throw name === 'InvalidStateError' ? new PasskeyAlreadyAdded() : error;
    }
  }
}
