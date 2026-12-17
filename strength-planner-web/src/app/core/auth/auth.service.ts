import { Location } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, map, Observable, of, Subject, switchMap, tap } from 'rxjs';
import { API_BASE_URL } from '../api/api-base';
import { ExerciseService } from '../api/exercise.service';
import { MacrocycleService } from '../api/macrocycle.service';
import { MesocycleService } from '../api/mesocycle.service';
import { OneRepMaxService } from '../api/one-rep-max.service';
import { SetQueue } from '../sets/set-queue.service';
import { LastActivity } from './last-activity';
import {
  AuthResponseDto,
  ChangeEmailDto,
  ChangePasswordDto,
  ConfirmEmailChangeDto,
  CurrentUserDto,
  DeleteAccountDto,
  LoginDto,
  PasskeyAnswerDto,
  RegisterDto,
  UpdateProfileDto,
  AuthOptionsDto,
  isPendingConfirmation,
  ConfirmEmailDto,
  ConfirmedEmailDto,
  RegisterResponse,
  ResetPasswordDto,
} from '../models/auth.models';
import { RELOAD_APP } from './app-reload';
import { PUBLIC_PAGES } from './public-pages';
import { accountOf, AuthTokenStorage, TOKEN_KEY } from './auth-token-storage';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = inject(API_BASE_URL);
  private readonly tokenStorage = inject(AuthTokenStorage);
  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private readonly exerciseService = inject(ExerciseService);
  private readonly mesocycleService = inject(MesocycleService);
  private readonly macrocycleService = inject(MacrocycleService);
  private readonly oneRepMaxService = inject(OneRepMaxService);
  private readonly setQueue = inject(SetQueue);
  private readonly lastActivity = inject(LastActivity);

  readonly token = this.tokenStorage.token;

  private readonly sessionEndedSubject = new Subject<void>();

  /**
   * Javlja se kada prijava prestane da važi ili kada se prijavi drugi nalog.
   *
   * Zahtev koji je tada još u toku pripada prethodnoj prijavi: njegov odgovor bi upisao podatke tog
   * naloga u keševe koje je `resetUserCaches` upravo ispraznio. Presretač ga zato prekida.
   */
  readonly sessionEnded$ = this.sessionEndedSubject.asObservable();

  private readonly currentUserSignal = signal<CurrentUserDto | null>(null);
  readonly currentUser = this.currentUserSignal.asReadonly();

  /**
   * Adresa slike profila kao `blob:` URL, ili null ako je nema.
   *
   * Slika se ne može staviti u `<img src>` direktno: `GET /api/auth/avatar` traži
   * Authorization zaglavlje, a `<img>` ga ne šalje. Zato se dohvata kao blob i pravi se
   * lokalni URL.
   *
   * Taj URL je keš vezan za korisnika i mora da se poništi pri promeni identiteta — vidi
   * `resetUserCaches`. Uz to se `revokeObjectURL` mora pozvati na svakoj zameni, jer
   * pregledač drži blob u memoriji dok URL postoji.
   */
  private readonly avatarUrlSignal = signal<string | null>(null);
  readonly avatarUrl = this.avatarUrlSignal.asReadonly();

  /**
   * Da li je slika već tražena od servera u ovoj sesiji.
   *
   * Bez ovoga svaki ekran koji prikazuje sliku dohvata do dva megabajta pri svakom
   * otvaranju, a API na sve odgovore šalje `Cache-Control: no-store`, pa keš pregledača
   * ne pomaže: profil → izmena → profil bila su tri preuzimanja iste slike. Zastavica se
   * pamti odvojeno od URL-a, jer „nema sliku" je isto tako odgovor koji ne treba ponovo
   * tražiti.
   */
  private avatarFetched = false;

  readonly isAuthenticated = computed(() => this.token() !== null);

  private readonly reloadApp = inject(RELOAD_APP);

  constructor() {
    const view = inject(DOCUMENT).defaultView;
    const listener = (event: StorageEvent) => this.followOtherTab(event);
    view?.addEventListener('storage', listener);
    inject(DestroyRef).onDestroy(() => view?.removeEventListener('storage', listener));
  }

  login(dto: LoginDto): Observable<AuthResponseDto> {
    return this.http
      .post<AuthResponseDto>(`${this.apiUrl}/auth/login`, dto)
      .pipe(tap((response) => this.handleAuthenticated(response)));
  }

  /** Isto što i prijava lozinkom, sa potpisom uređaja umesto nje. */
  signInWithPasskey(answer: PasskeyAnswerDto): Observable<AuthResponseDto> {
    return this.http
      .post<AuthResponseDto>(`${this.apiUrl}/auth/passkeys/login`, answer)
      .pipe(tap((response) => this.handleAuthenticated(response)));
  }

  /** Prijavljuje, osim kada server prvo traži potvrdu adrese. */
  register(dto: RegisterDto): Observable<RegisterResponse> {
    return this.http.post<RegisterResponse>(`${this.apiUrl}/auth/register`, dto).pipe(
      tap((response) => {
        if (!isPendingConfirmation(response)) {
          this.handleAuthenticated(response);
        }
      }),
    );
  }

  options(): Observable<AuthOptionsDto> {
    return this.http.get<AuthOptionsDto>(`${this.apiUrl}/auth/options`);
  }

  /** Server odgovara isto bez obzira na to da li adresa ima nalog. */
  requestPasswordReset(email: string): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/auth/forgot-password`, { email });
  }

  resendConfirmation(email: string): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/auth/resend-confirmation`, { email });
  }

  confirmEmail(dto: ConfirmEmailDto): Observable<ConfirmedEmailDto> {
    return this.http.post<ConfirmedEmailDto>(`${this.apiUrl}/auth/confirm-email`, dto);
  }

  /**
   * Postavlja novu lozinku. Server pri tome odjavljuje sve uređaje, pa se i ovaj odjavljuje, ako je na
   * njemu prijavljen baš taj nalog.
   */
  resetPassword(dto: ResetPasswordDto): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/auth/reset-password`, dto).pipe(
      tap(() => {
        const signedIn = accountOf(this.tokenStorage.accessToken());
        // Link nosi id bez crtica, a token sa crticama.
        if (signedIn && signedIn.replace(/-/g, '') === dto.userId.replace(/-/g, '')) {
          this.endSession();
        }
      }),
    );
  }

  /**
   * Zahteva promenu adrese. Server šalje link na novu adresu, pa se `pendingEmailMasked` pojavljuje u
   * odgovoru `/auth/me`; adresa naloga se ne menja dok se link ne potvrdi.
   *
   * Ako osvežavanje stanja ne uspe, zahtev je ipak prihvaćen i javlja se uspeh: lažna greška bi
   * naterala korisnika da pošalje isto još jednom.
   */
  changeEmail(dto: ChangeEmailDto): Observable<void> {
    return this.http
      .post<void>(`${this.apiUrl}/auth/change-email`, dto)
      .pipe(switchMap(() => this.refreshMe()));
  }

  /** Odustaje od promene adrese koja čeka potvrdu; link iz poruke tada prestaje da važi. */
  cancelEmailChange(): Observable<void> {
    return this.http
      .post<void>(`${this.apiUrl}/auth/cancel-email-change`, null)
      .pipe(switchMap(() => this.refreshMe()));
  }

  /**
   * Potvrđuje novu adresu linkom iz poruke. Server pri tome odjavljuje sve uređaje, pa se i ovaj
   * odjavljuje, ako je na njemu prijavljen baš taj nalog; ekran zatim prijavljuje novom adresom.
   */
  confirmEmailChange(dto: ConfirmEmailChangeDto): Observable<ConfirmedEmailDto> {
    return this.http
      .post<ConfirmedEmailDto>(`${this.apiUrl}/auth/confirm-email-change`, dto)
      .pipe(
        tap(() => {
          const signedIn = accountOf(this.tokenStorage.accessToken());
          // Link nosi id bez crtica, a token sa crticama.
          if (signedIn && signedIn.replace(/-/g, '') === dto.userId.replace(/-/g, '')) {
            this.endSession();
          }
        }),
      );
  }

  loadMe(): Observable<CurrentUserDto> {
    return this.http
      .get<CurrentUserDto>(`${this.apiUrl}/auth/me`)
      .pipe(tap((user) => this.currentUserSignal.set(user)));
  }

  updateProfile(dto: UpdateProfileDto): Observable<CurrentUserDto> {
    return this.http
      .put<CurrentUserDto>(`${this.apiUrl}/auth/profile`, dto)
      .pipe(tap((user) => this.currentUserSignal.set(user)));
  }

  /**
   * Menja lozinku. Server pri tome poništava sve ranije prijave, na svim uređajima, pa u
   * odgovoru stižu novi tokeni — bez njih bi korisnik promenom lozinke izbacio sam sebe.
   */
  changePassword(dto: ChangePasswordDto): Observable<AuthResponseDto> {
    return this.http
      .post<AuthResponseDto>(`${this.apiUrl}/auth/change-password`, dto)
      .pipe(
        tap((response) => {
          // Odjava dok je odgovor bio na putu ne sme da se poništi: tokeni se čuvaju samo ako je
          // uređaj i dalje prijavljen, i to istim nalogom.
          if (
            this.tokenStorage.refreshToken() &&
            accountOf(this.tokenStorage.accessToken()) === response.userId
          ) {
            this.tokenStorage.save(response.token, response.refreshToken);
          }
        }),
      );
  }

  /**
   * Dohvata sliku profila, ili vraća već dohvaćenu.
   *
   * 404 nije greška nego odgovor: nalog nema sliku. Zato se ovde i hvata — ranije je
   * greška prolazila do pozivaoca, `setAvatarBlob` se nije izvršio, i prethodno dohvaćena
   * slika ostajala je na ekranu i posle brisanja na serveru.
   */
  loadAvatar(): Observable<string | null> {
    if (this.avatarFetched) {
      return of(this.avatarUrlSignal());
    }

    return this.http.get(`${this.apiUrl}/auth/avatar`, { responseType: 'blob' }).pipe(
      map((blob) => this.setAvatarBlob(blob)),
      catchError((error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 404) {
          this.clearAvatar();
          this.avatarFetched = true;
          return of(null);
        }

        throw error;
      }),
    );
  }

  /** Ponovo čita nalog, a neuspeh čitanja ne pretvara u grešku radnje koja je već uspela. */
  private refreshMe(): Observable<void> {
    return this.loadMe().pipe(
      map(() => undefined),
      catchError(() => of(undefined)),
    );
  }

  /** Traži sliku ponovo pri sledećem čitanju. */
  private invalidateAvatar(): void {
    this.avatarFetched = false;
  }

  /**
   * Otprema sliku profila kao multipart.
   *
   * Namerno ne base64 u JSON-u: base64 uveća sadržaj za trećinu i tera ceo zahtev u
   * memoriju kao string pre nego što se veličina proveri.
   */
  uploadAvatar(file: File): Observable<CurrentUserDto> {
    const body = new FormData();
    body.append('file', file, file.name);

    return this.http.put<CurrentUserDto>(`${this.apiUrl}/auth/avatar`, body).pipe(
      tap((user) => {
        this.currentUserSignal.set(user);
        // Nova slika je na serveru; keširana je od sada zastarela.
        this.invalidateAvatar();
      }),
    );
  }

  removeAvatar(): Observable<CurrentUserDto> {
    return this.http.delete<CurrentUserDto>(`${this.apiUrl}/auth/avatar`).pipe(
      tap((user) => {
        this.currentUserSignal.set(user);
        this.clearAvatar();
        // Posle uspešnog brisanja se zna da slike nema, pa nema šta da se traži: bez ovoga
        // bi prvi naredni ekran poslao zahtev samo da dobije 404.
        this.avatarFetched = true;
      }),
    );
  }

  /** Kopija podataka koje baza čuva uz nalog, kao JSON fajl. */
  exportData(): Observable<Blob> {
    return this.http.get(`${this.apiUrl}/auth/export`, { responseType: 'blob' });
  }

  /**
   * Nepovratno briše nalog, pa odjavljuje.
   *
   * Lokalno se prijava gasi kroz isti `endSession()` kao i pri običnoj odjavi: tokeni,
   * keširani podaci i slika prethodnog naloga moraju da odu istim putem, jer je taj put
   * jedini koji je pokriven testovima. Serveru nema šta da se javlja: prijave su obrisane
   * zajedno sa nalogom.
   */
  deleteAccount(dto: DeleteAccountDto): Observable<void> {
    return this.http
      .post<void>(`${this.apiUrl}/auth/delete-account`, dto)
      // Po završetku, ne po odgovoru: `endSession()` javlja kraj prijave, što presretač pretvara u
      // otkazivanje zahteva, a otkazan zahtev ne isporučuje vrednost koju još nosi.
      .pipe(
        tap({
          complete: () => {
            // Nalog više ne postoji, pa ni serije koje su čekale da se u njega upišu.
            this.setQueue.clearAccount();
            this.endSession();
          },
        }),
      );
  }

  /**
   * Odjava na zahtev korisnika: gasi prijavu na serveru, pa na uređaju.
   *
   * Uređaj se ne čeka: bez mreže se odjavljuje odmah, a prijava na serveru tada ističe sama.
   */
  logout(): void {
    const refreshToken = this.tokenStorage.refreshToken();
    if (refreshToken) {
      this.http
        .post<void>(`${this.apiUrl}/auth/logout`, { refreshToken })
        .subscribe({ error: () => undefined });
    }

    this.endSession();
  }

  /** Briše prijavu sa ovog uređaja, kada je server više ne priznaje ili je već ugašena. */
  endSession(): void {
    this.tokenStorage.clear();
    this.lastActivity.clear();
    this.currentUserSignal.set(null);
    this.resetUserCaches();

    // Javne stranice se ne napuštaju zato što je stara prijava istekla: ko čita politiku ili je otvorio
    // link iz poruke, ostaje na njoj. Adresa se čita iz pregledača, jer pri pokretanju ruter još nije
    // stigao do nje.
    const path = this.location.path();
    if (!PUBLIC_PAGES.some((page) => path.startsWith(page))) {
      void this.router.navigate(['/login']);
    }
  }

  /** Pravi lokalni URL za sliku i pušta prethodni. */
  private setAvatarBlob(blob: Blob): string | null {
    this.clearAvatar();

    if (blob.size === 0) {
      return null;
    }

    const url = URL.createObjectURL(blob);
    this.avatarUrlSignal.set(url);
    this.avatarFetched = true;

    return url;
  }

  private clearAvatar(): void {
    this.avatarFetched = false;
    const previous = this.avatarUrlSignal();
    if (previous) {
      // Bez ovoga pregledač drži svaku ranije dohvaćenu sliku u memoriji do osvežavanja
      // stranice - a slika je do dva megabajta.
      URL.revokeObjectURL(previous);
    }
    this.avatarUrlSignal.set(null);
  }

  /**
   * Prati prijavu iz drugih tabova. Isti nalog sa novim tokenom se samo preuzima; odjava
   * odjavljuje i ovaj tab; drugi nalog ponovo učitava aplikaciju, da ništa od prethodnog ne
   * ostane na ekranu.
   */
  private followOtherTab(event: StorageEvent): void {
    // `key` je null kada je skladište ispražnjeno celo.
    if (event.key !== null && event.key !== TOKEN_KEY) {
      return;
    }

    const before = this.tokenStorage.token();
    this.tokenStorage.sync();
    const after = this.tokenStorage.token();

    if (!after) {
      if (before) {
        this.endSession();
      }
    } else if (accountOf(before) !== accountOf(after)) {
      this.reloadApp();
    }
  }

  private handleAuthenticated(response: AuthResponseDto): void {
    // Prvo vreme, pa tokeni: provera neaktivnosti koja vidi nove tokene mora da nađe i ovo vreme, a ne
    // ono od pre sat vremena zbog kog je prethodna prijava i ugašena.
    this.lastActivity.record(Date.now());
    this.tokenStorage.save(response.token, response.refreshToken);
    this.currentUserSignal.set({ id: response.userId, email: response.email });
    // Novi identitet — keširani podaci prethodnog korisnika ne smeju da procure.
    this.resetUserCaches();
    // Serije koje ovaj nalog nije stigao da pošalje čekaju ga na telefonu.
    this.setQueue.resume();
  }

  /**
   * Prazni sve keševe vezane za korisnika.
   *
   * Servisi žive na nivou cele aplikacije, pa promena identiteta bez osvežavanja stranice
   * ostavlja podatke prethodnog korisnika u memoriji. **Svaki servis koji kešira korisničke
   * podatke mora da bude naveden ovde.** `auth.service.spec.ts` proverava ova četiri —
   * peti, dodat kasnije, neće biti pokriven dok se i tamo ne doda.
   */
  private resetUserCaches(): void {
    // Prvo se prekidaju zahtevi u toku, pa se prazne keševi: obrnutim redom bi odgovor koji stigne
    // između to dvoje ponovo napunio keš.
    this.sessionEndedSubject.next();
    this.exerciseService.reset();
    this.mesocycleService.reset();
    this.macrocycleService.reset();
    this.oneRepMaxService.reset();
    // Zaboravlja ono što drži u memoriji; upisane serije ostaju na telefonu za isti nalog.
    this.setQueue.reset();
    // Slika prethodnog naloga je isto keširan korisnički podatak: `blob:` URL ostaje
    // upotrebljiv dok se ne poništi, pa bi bez ovoga lice prethodnog korisnika stajalo na
    // profilu narednog do osvežavanja stranice.
    this.clearAvatar();
  }
}
