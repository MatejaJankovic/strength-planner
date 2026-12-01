import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthTokenStorage } from '../../core/auth/auth-token-storage';
import { PrivacyPage } from './privacy-page';

describe('PrivacyPage', () => {
  let fixture: ComponentFixture<PrivacyPage>;
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PrivacyPage);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  function answer(
    controllerName: string | null,
    contactEmail: string | null,
    mail: {
      emailEnabled?: boolean;
      mailProviderName?: string | null;
      mailDataLocation?: 'EU' | 'US' | null;
      backupsEnabled?: boolean;
    } = {},
  ): void {
    http
      .expectOne((request) => request.url.endsWith('/privacy'))
      .flush({ version: '2026-03-05', controllerName, contactEmail, ...mail });
    fixture.detectChanges();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  }

  it('prikazuje rukovaoca, adresu i datum verzije sa servera', () => {
    answer('Primer Osoba', 'privatnost@primer.com');

    expect(text()).toContain('Primer Osoba');
    expect(text()).toContain('verzija od 5. 3. 2026.');
    expect(
      fixture.nativeElement.querySelector('a[href="mailto:privatnost@primer.com"]'),
    ).not.toBeNull();
  });

  it('servis za poštu navodi kao primaoca samo kada server šalje poštu', () => {
    answer('Primer Osoba', 'p@primer.com', { emailEnabled: true, mailProviderName: 'Primer Pošta' });

    expect(text()).toContain('šalje Primer Pošta');
    expect(text()).toContain('koji je nije potvrdio, briše se 7 dana posle registracije');
    expect(text()).toContain('o pokušaju registracije');
  });

  it('za servis u Evropskoj uniji to i kaže, bez pasusa o prenosu u SAD', () => {
    answer('Primer Osoba', 'p@primer.com', {
      emailEnabled: true,
      mailProviderName: 'Primer Pošta',
      mailDataLocation: 'EU',
    });

    expect(text()).toContain('šalje Primer Pošta, u Evropskoj uniji; njemu stižu');
    expect(text()).not.toContain('Sjedinjenim Američkim Državama');
  });

  it('za servis u SAD ne tvrdi da je u Evropskoj uniji i opisuje prenos', () => {
    answer('Primer Osoba', 'p@primer.com', {
      emailEnabled: true,
      mailProviderName: 'Primer Pošta',
      mailDataLocation: 'US',
    });

    expect(text()).toContain('šalje Primer Pošta; njemu stižu');
    expect(text()).toContain(
      'Primer Pošta podatke iz poruka (tvoju email adresu, sadržaj poruke zajedno sa linkom i zapise o slanju) obrađuje i čuva u Sjedinjenim Američkim Državama',
    );
    // Zaštitu koju niko nije proverio politika ne sme da tvrdi.
    expect(text()).not.toContain('ugovorne klauzule');
  });

  it('kada server ne kaže gde se podaci čuvaju, ne tvrdi ni jedno ni drugo', () => {
    answer('Primer Osoba', 'p@primer.com', {
      emailEnabled: true,
      mailProviderName: 'Primer Pošta',
      mailDataLocation: null,
    });

    expect(text()).toContain('šalje Primer Pošta; njemu stižu');
    expect(text()).not.toContain('Sjedinjenim Američkim Državama');
  });

  it('sa rezervnim kopijama kaže gde su i koliko u njima traju obrisani podaci', () => {
    answer('Primer Osoba', 'p@primer.com', { backupsEnabled: true });

    expect(text()).toContain('Server i rezervne kopije nalaze se kod kompanije Hetzner');
    expect(text()).toContain('oko šest meseci');
    expect(text()).toContain('vrati iz kopije');
    expect(text()).not.toContain('se ne prave');
  });

  it('bez rezervnih kopija ne obećava ih, i kaže šta to znači', () => {
    answer('Primer Osoba', 'p@primer.com', { backupsEnabled: false });

    expect(text()).toContain('Server se nalazi kod kompanije Hetzner');
    expect(text()).toContain('Rezervne kopije baze se ne prave');
    expect(text()).toContain('ne mogu da se vrate');
    expect(text()).not.toContain('šifrovane');
    expect(text()).not.toContain('oko šest meseci');
    expect(text()).not.toContain('vrati iz kopije');
  });

  it('dok server ne odgovori, o kopijama ne tvrdi ništa', () => {
    expect(text()).not.toContain('rezervne kopije');
    expect(text()).not.toContain('Rezervne kopije');
    answer(null, null);
  });

  it('bez pošte ne pominje ni servis ni brisanje nepotvrđenih naloga', () => {
    answer('Primer Osoba', 'p@primer.com', { emailEnabled: false, mailProviderName: null });

    expect(text()).not.toContain('Poruke o nalogu');
    expect(text()).not.toContain('dana posle registracije');
  });

  it('kaže da kontakt nije podešen umesto da prikaže prazno polje', () => {
    answer(null, null);

    expect(text()).toContain('nisu podešeni na ovom serveru');
    expect(fixture.nativeElement.querySelector('a[href^="mailto:"]')).toBeNull();
  });

  it('tekst ostaje čitljiv i kada server ne odgovori', () => {
    http
      .expectOne((request) => request.url.endsWith('/privacy'))
      .flush(null, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();

    expect(text()).toContain('trenutno nisu dostupni');
    // Bez odgovora se o kopijama ne tvrdi ni da postoje ni da ih nema.
    expect(text()).toContain('Podaci o rezervnim kopijama trenutno nisu dostupni');
    expect(text()).not.toContain('se ne prave');
    expect(text()).toContain('Aplikacija ne zamenjuje trenera ni lekara');
    expect(text()).toContain('navršenih 16 godina');
  });

  it('strelica nazad vodi na podešavanja prijavljenog, a ostale na prijavu', () => {
    answer(null, null);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const back: HTMLButtonElement = fixture.nativeElement.querySelector('.sub__back');

    back.click();
    expect(navigate).toHaveBeenLastCalledWith('/login');

    vi.spyOn(TestBed.inject(AuthTokenStorage), 'token').mockReturnValue('token');
    back.click();
    expect(navigate).toHaveBeenLastCalledWith('/settings');
  });
});
