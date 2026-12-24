import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ProfileHome } from './profile-home';
import { Sex } from '../../core/models/auth.models';

/**
 * Ekran profila je posle izdvajanja forme na `/profile/edit` postao pregled: naslov,
 * slika i pročitani podaci o vežbaču.
 *
 * Testovi forme (pol koji se vraća serveru, ime i visina koje čuvanje ne sme da obriše)
 * preseljeni su u `profile-edit.spec.ts` zajedno sa formom.
 */
describe('ProfileHome — pregled profila', () => {
  let fixture: ComponentFixture<ProfileHome>;
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        // Pločice dashboarda su routerLink-ovi; bez ruta router baca neuhvaćeno odbijanje.
        provideRouter([
          { path: 'analytics', children: [] },
          { path: 'exercises', children: [] },
          { path: 'templates', children: [] },
          { path: 'profile/edit', children: [] },
          { path: 'settings', children: [] },
        ]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function load(me: Record<string, unknown>, avatar?: Blob): void {
    fixture = TestBed.createComponent(ProfileHome);

    // Katalog vežbi se više ne čita ovde: lista i korak opterećenja su otišli na
    // /exercises, pa ovaj ekran traži samo profil i sliku.
    http.expectOne((request) => request.url.endsWith('/auth/me')).flush(me);

    const request = http.expectOne((candidate) => candidate.url.endsWith('/auth/avatar'));
    if (avatar) {
      request.flush(avatar);
    } else {
      request.flush(null, { status: 404, statusText: 'Not Found' });
    }
  }

  function component(): any {
    return fixture.componentInstance as any;
  }

  it('naslov je ime kada ga nalog ima', () => {
    load({ id: 'u1', email: 'ja@primer.com', displayName: 'Mateja', age: 27, bodyweightKg: 82.5 });

    expect(component().title()).toBe('Mateja');
  });

  it('naslov pada na email kada imena nema', () => {
    // Nalozi napravljeni pre uvođenja imena ga nemaju i nema odakle da im se izvede;
    // prazan naslov bi bio gori od email adrese.
    load({ id: 'u1', email: 'ja@primer.com', age: 27, bodyweightKg: 82.5 });

    expect(component().title()).toBe('ja@primer.com');
  });

  it('naslov pada na email i kada je ime samo razmak', () => {
    load({ id: 'u1', email: 'ja@primer.com', displayName: '   ', age: 27, bodyweightKg: 82.5 });

    expect(component().title()).toBe('ja@primer.com');
  });

  it('email ima mesto preloma ispred znaka @, a tekst ostaje isti', () => {
    // Dugačka adresa se na telefonu lomila usred domena („@gm / ail.com“). Mesto preloma je
    // ponuđeno ispred @; razmak u tekstu bi pokvario adresu koju neko prepisuje.
    load({ id: 'u1', email: 'imeiprezime@primer.com', displayName: 'Mateja', age: 27, bodyweightKg: 82.5 });
    fixture.detectChanges();

    const email = (fixture.nativeElement as HTMLElement).querySelector('.phead__email')!;
    const afterBreak: string[] = [];
    for (let node = email.querySelector('wbr')!.nextSibling; node; node = node.nextSibling) {
      afterBreak.push(node.textContent ?? '');
    }

    expect(email.textContent!.trim()).toBe('imeiprezime@primer.com');
    expect(afterBreak.join('').trim()).toBe('@primer.com');
  });

  it('i kada je naslov sam email, lomi se ispred znaka @ i ne ponavlja se ispod', () => {
    // Ime od samih razmaka se računa kao da ga nema.
    load({ id: 'u1', email: 'imeiprezime@primer.com', displayName: '   ', age: 27, bodyweightKg: 82.5 });
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.phead__title wbr')).not.toBeNull();
    expect(page.querySelector('.phead__title')!.textContent!.trim()).toBe('imeiprezime@primer.com');
    // Mesto preloma ne sme da uđe kao razmak u ono što čitač ekrana kaže.
    expect(page.querySelector('.phead__title')!.getAttribute('aria-label')).toBe('imeiprezime@primer.com');
    expect(page.querySelector('.phead__email')).toBeNull();
  });

  it('slovo u krugu je prvo slovo naslova, veliko', () => {
    load({ id: 'u1', email: 'ja@primer.com', displayName: 'mateja', age: 27, bodyweightKg: 82.5 });

    expect(component().initial()).toBe('M');
  });

  it('pregled prikazuje popunjene podatke sa jedinicama', () => {
    load({
      id: 'u1',
      email: 'ja@primer.com',
      displayName: 'Mateja',
      sex: Sex.Male,
      age: 27,
      bodyweightKg: 82.5,
      heightCm: 182.5,
      experienceLevel: 1,
    });

    const rows = component().summary() as { label: string; value: string }[];
    const byLabel = new Map(rows.map((row) => [row.label, row.value]));

    expect(byLabel.get('Uzrast')).toBe('27');
    expect(byLabel.get('Telesna masa')).toBe('82,5 kg');
    expect(byLabel.get('Visina')).toBe('182,5 cm');
    expect(byLabel.get('Nivo iskustva')).toBe('Srednji nivo');
    expect(byLabel.get('Pol')).toBe('Muški');
  });

  it('prazna polja se ne prikazuju kao prazni redovi', () => {
    // Visina i pol su opcioni na serveru. Red sa praznom vrednošću izgleda kao greška.
    load({ id: 'u1', email: 'ja@primer.com', age: 27, bodyweightKg: 82.5, experienceLevel: 0 });

    const labels = (component().summary() as { label: string }[]).map((row) => row.label);

    expect(labels).not.toContain('Visina');
    expect(labels).not.toContain('Pol');
    expect(labels).toContain('Uzrast');
  });

  it('nalog bez slike ne obara ekran', () => {
    // `forkJoin` pada na prvoj grešci, pa bi 404 na slici oborio i učitavanje profila.
    load({ id: 'u1', email: 'ja@primer.com', age: 27, bodyweightKg: 82.5 });

    expect(component().error()).toBeNull();
    expect(component().loading()).toBe(false);
    expect(component().avatarUrl()).toBeNull();
  });

  it('slika naloga se prikazuje kada postoji', () => {
    load(
      { id: 'u1', email: 'ja@primer.com', age: 27, bodyweightKg: 82.5, hasAvatar: true },
      new Blob([new Uint8Array([0xff, 0xd8, 0xff])], { type: 'image/jpeg' }),
    );

    expect(component().avatarUrl()).toMatch(/^blob:/);
  });

  it('dashboard vodi na statistiku, istoriju, vežbe i šablone', () => {
    load({ id: 'u1', email: 'ja@primer.com', displayName: 'Mateja', age: 27, bodyweightKg: 82.5 });
    fixture.detectChanges();

    const tiles: HTMLAnchorElement[] = Array.from(
      fixture.nativeElement.querySelectorAll('.dash__tile'),
    );

    // Ikonica je takođe tekst unutar plocice, pa se poredi samo naziv iz <span>.
    const labels = tiles.map((tile) => tile.querySelector('span')?.textContent?.trim());

    expect(labels).toEqual(['Statistika', 'Istorija', 'Vežbe', 'Šabloni']);
    expect(tiles.map((tile) => tile.getAttribute('href'))).toEqual([
      '/analytics',
      '/history',
      '/exercises',
      '/templates',
    ]);
  });

  it('zaglavlje nosi i olovku i zupčanik', () => {
    // Traženo je oboje iznad profila: izmena podataka i podešavanja naloga.
    load({ id: 'u1', email: 'ja@primer.com', displayName: 'Mateja', age: 27, bodyweightKg: 82.5 });
    fixture.detectChanges();

    const actions: HTMLAnchorElement[] = Array.from(
      fixture.nativeElement.querySelectorAll('.phead__action'),
    );

    expect(actions.map((action) => action.getAttribute('href'))).toEqual([
      '/profile/edit',
      '/settings',
    ]);
  });
});
