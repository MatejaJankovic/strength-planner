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

  it('zatvoren upit nije greška, a ostalo jeste', async () => {
    open(true);
    passkeys.signIn.mockRejectedValue(new PasskeyCancelled());
    await signIn();
    expect(text()).not.toContain('nije uspela');

    passkeys.signIn.mockRejectedValue(new Error('x'));
    await signIn();
    expect(text()).toContain('Prijava otiskom nije uspela');
  });
});
