import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { PasskeyCancelled, PasskeyService } from '../../core/auth/passkey.service';
import { LoginPage } from './login-page';

/** Dugme za prijavu otiskom: kada postoji i šta ekran radi kada uređaj odgovori. */
describe('LoginPage: prijava otiskom ili licem', () => {
  let passkeys: { supported: ReturnType<typeof vi.fn>; signIn: ReturnType<typeof vi.fn> };
  let fixture: ComponentFixture<LoginPage>;

  const text = () => {
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent!;
  };
  const signIn = () => (fixture.componentInstance as unknown as { signInWithPasskey(): Promise<void> }).signInWithPasskey();

  function open(enabled: boolean, supported = true): void {
    localStorage.clear();
    passkeys = { supported: vi.fn(() => supported), signIn: vi.fn(async () => ({})) };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'workout', children: [] }]),
        { provide: PasskeyService, useValue: passkeys },
      ],
    });
    fixture = TestBed.createComponent(LoginPage);
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.url.endsWith('/auth/options'))
      .flush({ emailEnabled: false, passkeysEnabled: enabled });
  }

  it.each([
    [true, true, true],
    [false, true, false],
    [true, false, false],
  ])('dugme: server %s, pregledač %s -> %s', (enabled, supported, shown) => {
    open(enabled, supported);

    expect(text().includes('Prijavi se otiskom ili licem')).toBe(shown);
  });

  it('posle uspeha vodi na trening', async () => {
    open(true);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');

    await signIn();

    expect(navigate).toHaveBeenCalledWith('/workout');
  });

  it('dugme na ekranu pokreće prijavu', () => {
    open(true);
    text();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.auth__passkey')!.click();

    expect(passkeys.signIn).toHaveBeenCalled();
  });

  it('prijava lozinkom i napuštanje ekrana prekidaju upit koji čeka', () => {
    open(true);
    const signals: AbortSignal[] = [];
    passkeys.signIn.mockImplementation((signal: AbortSignal) => {
      signals.push(signal);
      return new Promise(() => undefined);
    });
    const page = fixture.componentInstance as unknown as {
      form: { setValue(value: object): void };
      submit(): void;
      passkeyWaiting: { set(value: boolean): void };
      submitting: { set(value: boolean): void };
    };

    void signIn();
    page.form.setValue({ email: 'ja@primer.com', password: 'DovoljnoDugaLozinka1' });
    page.submit();
    expect(signals[0].aborted).toBe(true);

    // Kao da je prijava lozinkom odbijena, pa se ponovo pokušava otiskom.
    page.passkeyWaiting.set(false);
    page.submitting.set(false);
    void signIn();
    fixture.destroy();
    expect(signals[1].aborted).toBe(true);
  });

  it('zatvoren upit se kaže mirno, a ostalo kao greška', async () => {
    open(true);
    passkeys.signIn.mockRejectedValue(new PasskeyCancelled());
    await signIn();
    expect(text()).toContain('Uređaj nije potvrdio');
    expect(text()).not.toContain('nije uspela');

    passkeys.signIn.mockRejectedValue(new Error('x'));
    await signIn();
    expect(text()).toContain('Prijava otiskom nije uspela');
  });
});
