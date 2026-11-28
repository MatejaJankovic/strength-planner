import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { LoginPage } from './login-page';
import { RegisterWizard } from './register-wizard';

/** Šta prijava i registracija pokazuju kada server šalje poštu, a šta kada je ne šalje. */
describe('Prijava i registracija uz poštu', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'workout', children: [] },
          { path: 'onboarding', children: [] },
        ]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function open<T>(component: new () => T, emailEnabled: boolean): ComponentFixture<T> {
    const fixture = TestBed.createComponent(component as any) as ComponentFixture<T>;
    http.expectOne((request) => request.url.endsWith('/auth/options')).flush({ emailEnabled });
    fixture.detectChanges();
    return fixture;
  }

  function text(fixture: ComponentFixture<unknown>): string {
    return (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  }

  function post(path: string) {
    return http.expectOne((request) => request.method === 'POST' && request.url.endsWith(path));
  }

  function signIn(fixture: ComponentFixture<LoginPage>): void {
    const component = fixture.componentInstance as any;
    component.form.setValue({ email: 'ja@primer.com', password: 'DovoljnoDugaLozinka1' });
    component.submit();
  }

  it('link za zaboravljenu lozinku postoji samo uz poštu', () => {
    expect(text(open(LoginPage, true))).toContain('Zaboravljena lozinka?');
    expect(text(open(LoginPage, false))).not.toContain('Zaboravljena lozinka?');
  });

  function fail(fixture: ComponentFixture<LoginPage>): void {
    signIn(fixture);
    post('/auth/login').flush(
      { errors: ['Pogrešan email ili lozinka.'] },
      { status: 401, statusText: 'Unauthorized' },
    );
    fixture.detectChanges();
  }

  function resendButton(fixture: ComponentFixture<unknown>): HTMLButtonElement | null {
    return fixture.nativeElement.querySelector('.link-button');
  }

  // Server ne kaže da li nalog čeka potvrdu, pa se pomoć nudi posle svake neuspele prijave.
  it('posle neuspele prijave nudi ponovno slanje na unetu adresu, i može da se zatraži opet', () => {
    const fixture = open(LoginPage, true);
    fail(fixture);

    expect(text(fixture)).toContain('Pogrešan email ili lozinka');
    expect(text(fixture)).toContain('Prijava radi tek kada potvrdiš adresu');

    for (let attempt = 0; attempt < 2; attempt++) {
      resendButton(fixture)!.click();
      const resend = post('/auth/resend-confirmation');
      expect(resend.request.body).toEqual({ email: 'ja@primer.com' });
      resend.flush(null, { status: 202, statusText: 'Accepted' });
      fixture.detectChanges();
    }

    expect(text(fixture)).toContain('najviše jedna u 2 minuta i 3 na sat');
  });

  it('bez pošte ne nudi ponovno slanje', () => {
    const fixture = open(LoginPage, false);
    fail(fixture);

    expect(resendButton(fixture)).toBeNull();
  });

  function register(fixture: ComponentFixture<RegisterWizard>) {
    const component = fixture.componentInstance as any;
    component.form.patchValue({
      displayName: 'Mateja',
      email: 'ja@primer.com',
      password: 'DovoljnoDugaLozinka1',
      experienceLevel: '1',
      privacyConsent: true,
    });
    component.step.set(6);
    component.next();
    return post('/auth/register');
  }

  it('kada treba potvrda, registracija ne prijavljuje nego upućuje na poštu', () => {
    const fixture = open(RegisterWizard, true);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate');

    register(fixture).flush({ confirmationRequired: true }, { status: 202, statusText: 'Accepted' });
    fixture.detectChanges();

    expect(text(fixture)).toContain('Proveri poštu');
    expect(text(fixture)).toContain('Na ja@primer.com stiže poruka');
    expect(text(fixture)).toContain('posle 7 dana');
    expect(fixture.nativeElement.querySelector('form')).toBeNull();
    expect(localStorage.getItem('strength-planner.token')).toBeNull();
    expect(navigate).not.toHaveBeenCalled();

    expect(fixture.nativeElement.querySelector('a[href="/login?returnUrl=%2Fonboarding%3Fwizard%3D1"]'))
      .not.toBeNull();

    // Dugme ostaje: poruka poslata pre isteka razmaka ne stiže, pa mora da se zatraži opet.
    for (let attempt = 0; attempt < 2; attempt++) {
      (fixture.nativeElement.querySelector('.auth__submit') as HTMLButtonElement).click();
      const resend = post('/auth/resend-confirmation');
      expect(resend.request.body).toEqual({ email: 'ja@primer.com' });
      resend.flush(null, { status: 202, statusText: 'Accepted' });
      fixture.detectChanges();
    }
  });

  it('bez potvrde registracija prijavljuje i vodi na unos maksimuma', () => {
    const fixture = open(RegisterWizard, false);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    register(fixture).flush({
      userId: 'u1',
      email: 'ja@primer.com',
      token: 't',
      expiresAt: '',
      refreshToken: 'r',
    });

    expect(localStorage.getItem('strength-planner.token')).toBe('t');
    expect(navigate).toHaveBeenCalledWith(['/onboarding'], { queryParams: { wizard: 1 } });
  });

  it('napomena o lozinci prati to da li server šalje poštu', () => {
    for (const [emailEnabled, expected] of [
      [true, 'link kojim se potvrđuje nalog'],
      [false, 'Nema oporavka lozinke'],
    ] as const) {
      const fixture = open(RegisterWizard, emailEnabled);
      (fixture.componentInstance as any).step.set(1);
      fixture.detectChanges();

      expect(text(fixture)).toContain(expected);
    }
  });
});
