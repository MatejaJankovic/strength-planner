import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { SettingsPage } from './settings-page';
import { AuthService } from '../../core/auth/auth.service';
import { ACCOUNT_DELETION_WORD } from '../../core/models/auth.models';
import { SetQueue } from '../../core/sets/set-queue.service';

/**
 * Podešavanja nose jedinu nepovratnu operaciju u aplikaciji, pa je ovde i najviše da se
 * pokrije: kada dugme za brisanje sme da oživi, šta ide u zahtev, i šta ostaje na ekranu
 * kada server odbije.
 *
 * `canDelete` je `computed` nad `toSignal(deleteForm.valueChanges)`, a ne nad
 * `deleteForm.valid` — jer `AbstractControl.valid` nije signal, pa bi se izračunao jednom
 * nad praznom formom i dugme nikada ne bi oživelo. Ta greška je već jednom stigla do
 * ekrana, u čarobnjaku za registraciju, i uhvaćena je samo klikanjem kroz aplikaciju.
 * Testovi ispod je hvataju.
 */
describe('SettingsPage', () => {
  let fixture: ComponentFixture<SettingsPage>;
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        // logout() i back() preusmeravaju; bez ruta router baca neuhvaćeno odbijanje.
        provideRouter([
          { path: 'login', children: [] },
          { path: 'profile', children: [] },
        ]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SettingsPage);
    http.expectOne((request) => request.url.endsWith('/auth/options')).flush({ emailEnabled: false });
    http.expectOne((request) => request.url.endsWith('/privacy')).flush({ backupsEnabled: false });
    // Nalog se čita pri otvaranju: promena adrese koja čeka živi na serveru.
    http
      .expectOne((request) => request.url.endsWith('/auth/me') && request.method === 'GET')
      .flush({ id: 'u1', email: 'ja@primer.com', pendingEmailMasked: null });
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  function component(): any {
    return fixture.componentInstance as any;
  }

  function fillDelete(password: string, confirmation: string): void {
    component().deleteForm.setValue({ currentPassword: password, confirmation });
    fixture.detectChanges();
  }

  it('o oporavku lozinke govori ono što server radi', () => {
    // Odgovor iz beforeEach: pošta ne radi.
    expect(fixture.nativeElement.textContent).toContain('Nema oporavka lozinke');

    component().emailEnabled.set(true);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).not.toContain('Nema oporavka lozinke');
    expect(fixture.nativeElement.textContent).toContain('sa ekrana za prijavu');
  });

  it('rezervne kopije uz brisanje naloga pominje samo kada server kaže da ih pravi', () => {
    // Odgovor iz beforeEach: kopije se ne prave.
    expect(fixture.nativeElement.textContent).not.toContain('rezervnim kopijama');

    // Nov ekran, da bi se videlo da rečenica dolazi iz odgovora servera, a ne iz ručno postavljenog polja.
    const second = TestBed.createComponent(SettingsPage);
    http.expectOne((request) => request.url.endsWith('/auth/options')).flush({ emailEnabled: false });
    http.expectOne((request) => request.url.endsWith('/privacy')).flush({ backupsEnabled: true });
    http
      .expectOne((request) => request.url.endsWith('/auth/me') && request.method === 'GET')
      .flush({ id: 'u1', email: 'ja@primer.com', pendingEmailMasked: null });
    second.detectChanges();

    expect(second.nativeElement.textContent).toContain('šifrovanim rezervnim kopijama');
  });

  // --- kopija podataka ---------------------------------------------------------

  function exportButton(): HTMLButtonElement {
    return [...fixture.nativeElement.querySelectorAll('button')].find((button) =>
      /Preuzmi podatke|Pripremam/.test(button.textContent),
    ) as HTMLButtonElement;
  }

  function expectExport() {
    return http.expectOne((request) => request.url.endsWith('/auth/export'));
  }

  it('preuzima fajl pod imenom koje server koristi', () => {
    const create = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:probni');
    const clicked: string[][] = [];
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      clicked.push([this.getAttribute('href')!, this.download]);
    });

    exportButton().click();
    fixture.detectChanges();
    expect(exportButton().disabled).toBe(true);

    const request = expectExport();
    expect(request.request.responseType).toBe('blob');
    const file = new Blob(['{}'], { type: 'application/json' });
    request.flush(file);

    expect(create).toHaveBeenCalledWith(file);
    expect(clicked).toEqual([['blob:probni', 'strength-planner-podaci.json']]);
    vi.restoreAllMocks();
  });

  it('neuspelo preuzimanje javlja grešku i pušta novi pokušaj', () => {
    exportButton().click();
    expectExport().flush(new Blob([]), { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Podaci nisu preuzeti');
    expect(exportButton().disabled).toBe(false);
  });

  // --- kapija za brisanje ----------------------------------------------------

  it('prazna forma ne pušta brisanje', () => {
    expect(component().canDelete()).toBe(false);
  });

  it('samo lozinka nije dovoljna', () => {
    fillDelete('DiplomskiRad2026', '');

    expect(component().canDelete()).toBe(false);
  });

  it('samo potvrdna reč nije dovoljna', () => {
    fillDelete('', ACCOUNT_DELETION_WORD);

    expect(component().canDelete()).toBe(false);
  });

  it('pogrešna reč ne pušta brisanje', () => {
    fillDelete('DiplomskiRad2026', 'DELETE');

    expect(component().canDelete()).toBe(false);
  });

  it('reč bez dijakritike ne prolazi', () => {
    // Reč koju ekran prikazuje je „OBRIŠI"; „OBRISI" je druga reč.
    fillDelete('DiplomskiRad2026', 'OBRISI');

    expect(component().canDelete()).toBe(false);
  });

  it('tačna reč pušta brisanje bez obzira na velika i mala slova', () => {
    for (const word of ['OBRIŠI', 'obriši', 'Obriši', ' obriši ']) {
      fillDelete('DiplomskiRad2026', word);

      expect(component().canDelete(), `reč "${word}" nije prihvaćena`).toBe(true);
    }
  });

  /**
   * Poređenje ne sme da zavisi od jezika. Server poredi ordinalno upravo zato što na
   * turskom „i" i „I" nisu isto slovo, a reč se završava tim slovom — pa bi ekran i server
   * mogli da se raziđu na istom unosu iako im je reč ista.
   */
  it('poređenje ne zavisi od jezika prikaza', () => {
    fillDelete('DiplomskiRad2026', 'obriši');

    expect(component().canDelete()).toBe(true);
    expect(ACCOUNT_DELETION_WORD.toLowerCase().toUpperCase()).toBe(ACCOUNT_DELETION_WORD);
  });

  // --- zahtev ----------------------------------------------------------------

  it('brisanje šalje lozinku i potvrdu, i odjavljuje', () => {
    fillDelete('DiplomskiRad2026', 'obriši');
    component().deleteAccount();

    const request = http.expectOne(
      (candidate) =>
        candidate.url.endsWith('/auth/delete-account') && candidate.method === 'POST',
    );

    expect(request.request.body).toEqual({
      currentPassword: 'DiplomskiRad2026',
      confirmation: 'obriši',
    });

    request.flush(null, { status: 204, statusText: 'No Content' });

    // Odjava je u servisu, jer token, keševi i slika moraju da odu istim putem kao pri
    // običnoj odjavi.
    expect(localStorage.getItem('strength-planner.token')).toBeNull();
  });

  it('odbijeno brisanje ostavlja poruku i ne dira formu', () => {
    fillDelete('PogresnaLozinka1', 'obriši');
    component().deleteAccount();

    http
      .expectOne((candidate) => candidate.url.endsWith('/auth/delete-account'))
      .flush(
        { errors: ['Pogrešan email ili lozinka.'] },
        { status: 400, statusText: 'Bad Request' },
      );

    expect(component().deleting()).toBe(false);
    expect(component().deleteError()).toContain('Pogrešan');
    // Korisnik mora da može da ispravi lozinku bez ponovnog kucanja reči.
    expect(component().deleteForm.controls.confirmation.value).toBe('obriši');
  });

  it('brisanje se ne šalje dok kapija ne propusti', () => {
    fillDelete('DiplomskiRad2026', 'DELETE');

    component().deleteAccount();

    // Nema zahteva - `afterEach` sa `http.verify()` bi pao da je nešto poslato.
    expect(component().deleting()).toBe(false);
  });

  it('odustajanje zatvara formu i briše upisanu lozinku', () => {
    component().openDelete();
    fillDelete('DiplomskiRad2026', 'obriši');

    component().cancelDelete();

    expect(component().deleteOpen()).toBe(false);
    expect(component().deleteForm.controls.currentPassword.value).toBe('');
    expect(component().deleteError()).toBeNull();
  });

  // --- lozinka ---------------------------------------------------------------

  it('promena lozinke ne šalje ništa dok se potvrda ne poklapa', () => {
    component().passwordForm.setValue({
      currentPassword: 'StaraLozinka1234',
      newPassword: 'NovaLozinka1234',
      confirmPassword: 'NestoDrugo1234',
    });

    component().changePassword();

    // Nema zahteva; `http.verify()` u `afterEach` to potvrđuje.
    expect(component().passwordForm.hasError('passwordMismatch')).toBe(true);
  });

  it('prazna promena lozinke kaže šta fali uz svako polje', () => {
    component().changePassword();
    fixture.detectChanges();

    const errors = [...fixture.nativeElement.querySelectorAll('.field__error')].map((error) => error.textContent.trim());
    expect(errors).toEqual(['Unesi trenutnu lozinku.', 'Unesi lozinku.', 'Ponovi novu lozinku.']);
  });

  it('nova lozinka od samih razmaka se ne šalje, i ekran kaže zašto', () => {
    const blank = ' '.repeat(12);
    component().passwordForm.setValue({ currentPassword: 'StaraLozinka1234', newPassword: blank, confirmPassword: blank });

    component().changePassword();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('#pw-new').closest('.field').textContent).toContain('Unesi lozinku.');
  });

  it('promena lozinke prazni formu posle uspeha', () => {
    component().passwordForm.setValue({
      currentPassword: 'StaraLozinka1234',
      newPassword: 'NovaLozinka1234',
      confirmPassword: 'NovaLozinka1234',
    });

    component().changePassword();

    const request = http.expectOne((candidate) =>
      candidate.url.endsWith('/auth/change-password'),
    );
    // Potvrda se ne šalje serveru; ona postoji samo da uhvati grešku u kucanju.
    expect(request.request.body).toEqual({
      currentPassword: 'StaraLozinka1234',
      newPassword: 'NovaLozinka1234',
    });

    request.flush({ userId: 'u1', email: 'ja@primer.com', token: 'nov', expiresAt: '' });

    // Lozinka ne sme da ostane u formi posle uspešne izmene.
    expect(component().passwordForm.controls.currentPassword.value).toBe('');
    expect(component().passwordSaved()).toBe(true);
  });

  // --- email adresa ----------------------------------------------------------

  function emailCard(): HTMLElement | undefined {
    return [...fixture.nativeElement.querySelectorAll('section.card')].find((card) =>
      (card as HTMLElement).textContent!.includes('Email adresa'),
    ) as HTMLElement | undefined;
  }

  function enableEmail(): void {
    component().emailEnabled.set(true);
    fixture.detectChanges();
  }

  function expectMe() {
    return http.expectOne((request) => request.url.endsWith('/auth/me') && request.method === 'GET');
  }

  /** Učitava nalog kao što to radi ostatak aplikacije, pa ga ekran čita iz servisa. */
  function loadAccount(pendingEmailMasked: string | null): void {
    TestBed.inject(AuthService).loadMe().subscribe();
    expectMe().flush({ id: 'u1', email: 'ja@primer.com', pendingEmailMasked });
    fixture.detectChanges();
  }

  function fillEmail(newEmail: string, currentPassword: string): void {
    component().emailForm.setValue({ newEmail, currentPassword });
    fixture.detectChanges();
  }

  it('kartica za adresu se ne prikazuje dok server ne kaže da šalje poštu', () => {
    // Odgovor iz beforeEach: pošta ne radi.
    expect(emailCard()).toBeUndefined();

    enableEmail();

    expect(emailCard()).toBeDefined();
  });

  it('zahtev nosi tačno novu adresu bez razmaka i lozinku, pa osvežava nalog', () => {
    enableEmail();
    loadAccount(null);
    fillEmail('  nova@primer.com ', 'DiplomskiRad2026');

    component().changeEmail();
    expect(component().savingEmail()).toBe(true);

    const request = http.expectOne(
      (candidate) => candidate.url.endsWith('/auth/change-email') && candidate.method === 'POST',
    );
    expect(request.request.body).toEqual({
      newEmail: 'nova@primer.com',
      currentPassword: 'DiplomskiRad2026',
    });
    request.flush({ message: 'x' }, { status: 202, statusText: 'Accepted' });

    // Stanje „čeka potvrdu" je na serveru, pa ga ekran čita ponovo umesto da ga pretpostavi.
    expectMe().flush({ id: 'u1', email: 'ja@primer.com', pendingEmailMasked: 'n***@primer.com' });
    fixture.detectChanges();

    expect(component().savingEmail()).toBe(false);
    expect(component().emailRequested()).toBe(true);
    // Lozinka ne sme da ostane u formi posle uspešnog zahteva.
    expect(component().emailForm.controls.currentPassword.value).toBe('');
    expect(emailCard()!.textContent).toContain('Poslali smo link na novu adresu');
    expect(emailCard()!.textContent).toContain('Čeka potvrdu');
    expect(emailCard()!.textContent).toContain('n***@primer.com');
  });

  it('uspeh se javlja i kada osvežavanje naloga ne uspe', () => {
    enableEmail();
    fillEmail('nova@primer.com', 'DiplomskiRad2026');

    component().changeEmail();
    http
      .expectOne((candidate) => candidate.url.endsWith('/auth/change-email'))
      .flush(null, { status: 202, statusText: 'Accepted' });
    expectMe().flush(null, { status: 500, statusText: 'Server Error' });

    // Zahtev je prihvaćen; lažna greška bi naterala korisnika da pošalje isto još jednom.
    expect(component().emailRequested()).toBe(true);
    expect(component().emailError()).toBeNull();
  });

  it('neispravna adresa ili prazna lozinka se ne šalju', () => {
    enableEmail();

    fillEmail('nije-adresa', 'DiplomskiRad2026');
    component().changeEmail();
    fillEmail('nova@primer.com', '');
    component().changeEmail();

    // Nema zahteva; `http.verify()` u `afterEach` to potvrđuje.
    expect(component().savingEmail()).toBe(false);
    expect(emailCard()!.textContent).toContain('Unesi lozinku');
  });

  it('poruka servera ostaje na ekranu, a forma se ne dira', () => {
    enableEmail();
    fillEmail('nova@primer.com', 'PogresnaLozinka1');

    component().changeEmail();
    http
      .expectOne((candidate) => candidate.url.endsWith('/auth/change-email'))
      .flush({ errors: ['Lozinka nije tačna.'] }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(component().savingEmail()).toBe(false);
    expect(component().emailRequested()).toBe(false);
    expect(emailCard()!.textContent).toContain('Lozinka nije tačna.');
    expect(component().emailForm.controls.newEmail.value).toBe('nova@primer.com');
  });

  it('bez pošte na serveru (503) prikazuje poruku servera', () => {
    enableEmail();
    fillEmail('nova@primer.com', 'DiplomskiRad2026');

    component().changeEmail();
    http
      .expectOne((candidate) => candidate.url.endsWith('/auth/change-email'))
      .flush(
        { errors: ['Slanje poruka nije uključeno na ovom serveru.'] },
        { status: 503, statusText: 'Service Unavailable' },
      );
    fixture.detectChanges();

    expect(emailCard()!.textContent).toContain('Slanje poruka nije uključeno');
  });

  it('promena koja čeka potvrdu pokazuje zamaskiranu adresu, a bez nje bloka nema', () => {
    enableEmail();
    loadAccount(null);
    expect(emailCard()!.textContent).not.toContain('Čeka potvrdu');

    loadAccount('n***@primer.com');

    expect(emailCard()!.textContent).toContain('Čeka potvrdu');
    expect(emailCard()!.textContent).toContain('n***@primer.com');
  });

  it('otkazivanje šalje zahtev, pa ponovo čita nalog i skida blok', () => {
    enableEmail();
    loadAccount('n***@primer.com');

    const cancel = [...emailCard()!.querySelectorAll('button')].find(
      (button) => button.textContent!.trim() === 'Otkaži',
    ) as HTMLButtonElement;
    cancel.click();
    fixture.detectChanges();
    expect(cancel.disabled).toBe(true);

    const request = http.expectOne(
      (candidate) =>
        candidate.url.endsWith('/auth/cancel-email-change') && candidate.method === 'POST',
    );
    request.flush(null, { status: 204, statusText: 'No Content' });
    expectMe().flush({ id: 'u1', email: 'ja@primer.com', pendingEmailMasked: null });
    fixture.detectChanges();

    expect(emailCard()!.textContent).not.toContain('Čeka potvrdu');
    expect(component().cancellingEmail()).toBe(false);
  });

  it('neuspelo otkazivanje javlja grešku i ostavlja blok', () => {
    enableEmail();
    loadAccount('n***@primer.com');

    component().cancelEmailChange();
    http
      .expectOne((candidate) => candidate.url.endsWith('/auth/cancel-email-change'))
      .flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(component().cancellingEmail()).toBe(false);
    expect(emailCard()!.textContent).toContain('Promena nije otkazana');
    expect(emailCard()!.textContent).toContain('Čeka potvrdu');
  });

  it('kartica za otisak postoji samo kada je server uključio passkey', () => {
    expect((fixture.nativeElement as HTMLElement).querySelector('app-passkey-card')).toBeNull();

    // Drugi ekran, sa serverom koji ima passkey: kartica dolazi iz odgovora, ne iz ruke.
    const other = TestBed.createComponent(SettingsPage);
    http.expectOne((request) => request.url.endsWith('/auth/options')).flush({ emailEnabled: false, passkeysEnabled: true });
    http.expectOne((request) => request.url.endsWith('/privacy')).flush({ backupsEnabled: false });
    http.expectOne((request) => request.url.endsWith('/auth/me') && request.method === 'GET').flush({ id: 'u1', email: 'ja@primer.com' });
    other.detectChanges();
    fixture = other;

    expect((fixture.nativeElement as HTMLElement).querySelector('app-passkey-card')).not.toBeNull();
    http.expectOne((request) => request.url.endsWith('/auth/passkeys') && request.method === 'GET').flush([]);
  });

  describe('odjava sa serijama koje nisu poslate', () => {
    const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 0));
    const sends = () => http.expectOne((candidate) => candidate.url.endsWith('/exercise-plans/p1/sets'));

    async function leaveOneUnsent(): Promise<SetQueue> {
      localStorage.setItem('strength-planner.token', `h.${btoa(JSON.stringify({ sub: 'u1' }))}.s`);
      const queue = TestBed.inject(SetQueue);
      queue.add({
        sessionId: 's1', planId: 'p1', exerciseId: 'e1', dayLabel: 'Day A', exerciseName: 'Bench Press',
        bodyweightLoadKg: 0, weightKg: 100, reps: 8, seconds: null, rir: 2, isFailure: false,
      });
      sends().error(new ProgressEvent('error'), { status: 0 });
      await settle();
      return queue;
    }

    it('prvo pokušava slanje, pa pita pre nego što ih obriše', async () => {
      const queue = await leaveOneUnsent();

      const leaving = component().logout() as Promise<void>;
      sends().error(new ProgressEvent('error'), { status: 0 });
      await leaving;
      fixture.detectChanges();

      expect(localStorage.getItem('strength-planner.token')).not.toBeNull();
      expect((fixture.nativeElement as HTMLElement).textContent).toContain('Serija koje nisu poslate: 1');

      component().discardSetsAndLogout();

      expect(localStorage.getItem('strength-planner.token')).toBeNull();
      expect(Object.keys(localStorage).filter((key) => key.includes('set-queue'))).toEqual([]);
      queue.reset();
    });

    it('odjavljuje bez pitanja kada slanje uspe', async () => {
      await leaveOneUnsent();

      const leaving = component().logout() as Promise<void>;
      sends().flush({ id: 'x', exercisePlanId: 'p1' });
      await leaving;

      expect(localStorage.getItem('strength-planner.token')).toBeNull();
    });
  });
});
