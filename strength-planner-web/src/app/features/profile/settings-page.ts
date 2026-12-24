import { Component, computed, DOCUMENT, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { Router, RouterLink } from '@angular/router';
import { extractErrorMessage } from '../../core/api/http-error';
import { PrivacyService } from '../../core/api/privacy.service';
import { AuthService } from '../../core/auth/auth.service';
import { SetQueue } from '../../core/sets/set-queue.service';
import {
  ACCOUNT_DELETION_WORD,
  EMAIL_CHANGE_HOURS,
  EMAIL_MAX_LENGTH,
  PASSWORD_MAX_LENGTH,
  PASSWORD_MIN_LENGTH,
} from '../../core/models/auth.models';
import { EmailAddress } from '../../shared/components/email-address/email-address';
import { PasskeyCard } from './passkey-card';
import { SubscreenHeader } from '../../shared/components/subscreen-header/subscreen-header';
import { ThemePicker } from '../../shared/components/theme-picker/theme-picker';
import { notBlank } from '../../shared/not-blank';

/** Mora da prati DataExportController.FileName na serveru. */
const EXPORT_FILE_NAME = 'strength-planner-podaci.json';
const EXPORT_ADDRESS_LIFETIME_MS = 60_000;

/**
 * Podešavanja: izgled aplikacije (tema), pa lozinka, email adresa, odjava i brisanje naloga.
 *
 * Izgled se menja odmah i važi samo za ovaj uređaj. Ostale tri stvari dele jedno svojstvo — tiču se
 * pristupa nalogu, a ne trenažnih podataka — pa su izdvojene sa ekrana profila, koji je sada pregled
 * i ulaz u ostale ekrane.
 */
/** Koliko odjava čeka na slanje preostalih serija pre nego što pita. */
const LOGOUT_SEND_MS = 5_000;

@Component({
  selector: 'app-settings-page',
  imports: [ReactiveFormsModule, RouterLink, MatIconModule, EmailAddress, SubscreenHeader, ThemePicker, PasskeyCard],
  templateUrl: './settings-page.html',
  styleUrl: './settings-page.scss',
})
export class SettingsPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly setQueue = inject(SetQueue);
  protected readonly loggingOut = signal(false);
  /** Koliko serija bi odjava obrisala; null dok se ne pita. */
  protected readonly unsentSets = signal<number | null>(null);
  private readonly privacy = inject(PrivacyService);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);

  protected readonly user = this.auth.currentUser;

  /** Null dok server ne odgovori: tada se o oporavku lozinke ne tvrdi ništa. */
  protected readonly emailEnabled = signal<boolean | null>(null);

  protected readonly passkeysEnabled = signal(false);

  /** Kopije se pominju uz brisanje naloga samo kada server kaže da ih pravi. */
  protected readonly backupsEnabled = signal(false);

  constructor() {
    this.auth.options().subscribe({
      next: (options) => {
        this.emailEnabled.set(options.emailEnabled);
        this.passkeysEnabled.set(options.passkeysEnabled === true);
      },
      error: () => undefined,
    });
    this.privacy.notice().subscribe({
      next: (notice) => this.backupsEnabled.set(notice.backupsEnabled),
      error: () => undefined,
    });
    // A change of address that waits lives on the server. The account read at sign-in does not carry it, so
    // without this the card would not show it until the app is reloaded.
    this.auth.loadMe().subscribe({ error: () => undefined });
  }

  protected readonly passwordMinLength = PASSWORD_MIN_LENGTH;
  protected readonly deletionWord = ACCOUNT_DELETION_WORD;

  // --- lozinka ---------------------------------------------------------------

  protected readonly savingPassword = signal(false);
  protected readonly passwordError = signal<string | null>(null);
  protected readonly passwordSaved = signal(false);

  /**
   * Potvrda nove lozinke nije formalnost: na serveru bez pošte nema oporavka lozinke, pa greška u
   * kucanju znači trajan gubitak naloga i svih podataka u njemu.
   */
  protected readonly passwordForm = this.fb.nonNullable.group(
    {
      currentPassword: ['', [Validators.required]],
      newPassword: [
        '',
        [
          notBlank,
          Validators.minLength(PASSWORD_MIN_LENGTH),
          Validators.maxLength(PASSWORD_MAX_LENGTH),
        ],
      ],
      confirmPassword: ['', [Validators.required]],
    },
    { validators: [matchingPasswords] },
  );

  // --- email adresa ----------------------------------------------------------

  protected readonly emailChangeHours = EMAIL_CHANGE_HOURS;
  protected readonly emailMaxLength = EMAIL_MAX_LENGTH;

  protected readonly savingEmail = signal(false);
  protected readonly emailError = signal<string | null>(null);
  /** Zahtev je prihvaćen: link je poslat na novu adresu, a promena čeka potvrdu. */
  protected readonly emailRequested = signal(false);
  protected readonly cancellingEmail = signal(false);
  protected readonly pendingError = signal<string | null>(null);

  /** Zamaskirana nova adresa dok promena čeka potvrdu; stanje je na serveru, ne u ovom ekranu. */
  protected readonly pendingEmail = computed(() => this.user()?.pendingEmailMasked ?? null);

  /**
   * Lozinka je ovde zahtev, ne formalnost: bez nje bi neko ko je zatekao otključan telefon preusmerio
   * nalog na svoju adresu, a zatim i oporavak lozinke.
   */
  protected readonly emailForm = this.fb.nonNullable.group({
    newEmail: ['', [Validators.required, trimmedEmail, Validators.maxLength(EMAIL_MAX_LENGTH)]],
    currentPassword: ['', [Validators.required, Validators.maxLength(PASSWORD_MAX_LENGTH)]],
  });

  protected changeEmail(): void {
    if (this.savingEmail()) {
      return;
    }

    if (this.emailForm.invalid) {
      this.emailForm.markAllAsTouched();
      return;
    }

    this.savingEmail.set(true);
    this.emailError.set(null);
    this.emailRequested.set(false);

    const { newEmail, currentPassword } = this.emailForm.getRawValue();

    this.auth.changeEmail({ newEmail: newEmail.trim(), currentPassword }).subscribe({
      next: () => {
        this.savingEmail.set(false);
        // Poruka ostaje dok se ne zatraži nova ili ne otkaže: stanje „čeka potvrdu" je na serveru i
        // ne nestaje samo od sebe, pa ni obaveštenje o njemu ne treba da nestane po tajmeru.
        this.emailRequested.set(true);
        // Lozinka ne sme da ostane u formi posle uspešnog zahteva.
        this.emailForm.reset();
      },
      error: (err: unknown) => {
        this.savingEmail.set(false);
        this.emailError.set(
          extractErrorMessage(err, 'Zahtev nije poslat. Proveri podatke i pokušaj ponovo.'),
        );
      },
    });
  }

  protected cancelEmailChange(): void {
    if (this.cancellingEmail()) {
      return;
    }

    this.cancellingEmail.set(true);
    this.pendingError.set(null);

    this.auth.cancelEmailChange().subscribe({
      next: () => {
        this.cancellingEmail.set(false);
        this.emailRequested.set(false);
      },
      error: (err: unknown) => {
        this.cancellingEmail.set(false);
        this.pendingError.set(
          extractErrorMessage(err, 'Promena nije otkazana. Pokušaj ponovo za koji trenutak.'),
        );
      },
    });
  }

  // --- kopija podataka ---------------------------------------------------------

  protected readonly exporting = signal(false);
  protected readonly exportError = signal<string | null>(null);

  protected exportData(): void {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);
    this.exportError.set(null);

    this.auth.exportData().subscribe({
      next: (file) => {
        this.exporting.set(false);
        this.save(file, EXPORT_FILE_NAME);
      },
      // Telo greške stiže kao Blob, pa se poruka iz njega ne čita.
      error: () => {
        this.exporting.set(false);
        this.exportError.set('Podaci nisu preuzeti. Pokušaj ponovo za koji trenutak.');
      },
    });
  }

  /** Preuzima sadržaj kao fajl: privremena adresa, klik na nju, pa oslobađanje. */
  private save(file: Blob, name: string): void {
    const address = URL.createObjectURL(file);
    const link = this.document.createElement('a');
    link.href = address;
    link.download = name;
    link.click();
    // Odmah posle klika bi neki pregledači izgubili fajl pre nego što ga preuzmu.
    setTimeout(() => URL.revokeObjectURL(address), EXPORT_ADDRESS_LIFETIME_MS);
  }

  // --- brisanje naloga -------------------------------------------------------

  protected readonly deleteOpen = signal(false);
  protected readonly deleting = signal(false);
  protected readonly deleteError = signal<string | null>(null);

  protected readonly deleteForm = this.fb.nonNullable.group({
    currentPassword: ['', [Validators.required]],
    confirmation: ['', [Validators.required]],
  });

  /**
   * Vrednost forme kao signal.
   *
   * `computed` prati samo signale, a `AbstractControl.valid` nije signal — bez ovoga se
   * `canDelete` izračuna jednom, nad praznom formom, i dugme nikada ne oživi. Ista greška
   * je već bila u čarobnjaku za registraciju i tamo se videla samo na ekranu.
   */
  private readonly deleteValue = toSignal(this.deleteForm.valueChanges, {
    initialValue: this.deleteForm.getRawValue(),
  });

  /**
   * Dugme za brisanje radi samo kada su i lozinka i tačna reč potvrde upisane.
   *
   * Reč se proverava i ovde, ne samo na serveru: dugme koje se može pritisnuti sa
   * pogrešnom rečju traži od korisnika da otkrije pravilo iz poruke o grešci.
   *
   * `toUpperCase` bez jezika je namerno. `toLocaleUpperCase('sr')` je vezivao pravilo za
   * jezik, a server poredi ordinalno — dve strane bi mogle da se raziđu na istom unosu
   * iako im je reč ista, i to je tačno onaj kvar zbog kog je poređenje na serveru i
   * promenjeno (na turskom „i" i „I" nisu isto slovo, a reč se završava tim slovom).
   */
  protected readonly canDelete = computed(() => {
    const value = this.deleteValue();

    return (
      (value.currentPassword ?? '').length > 0 &&
      (value.confirmation ?? '').trim().toUpperCase() === ACCOUNT_DELETION_WORD
    );
  });

  protected changePassword(): void {
    if (this.savingPassword()) {
      return;
    }

    if (this.passwordForm.invalid) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    this.savingPassword.set(true);
    this.passwordError.set(null);
    this.passwordSaved.set(false);

    const { currentPassword, newPassword } = this.passwordForm.getRawValue();

    this.auth.changePassword({ currentPassword, newPassword }).subscribe({
      next: () => {
        this.savingPassword.set(false);
        this.passwordSaved.set(true);
        // Lozinka ne sme da ostane u formi posle uspešne izmene.
        this.passwordForm.reset();
        setTimeout(() => this.passwordSaved.set(false), 3200);
      },
      error: (err: unknown) => {
        this.savingPassword.set(false);
        this.passwordError.set(
          extractErrorMessage(err, 'Lozinka nije promenjena. Proveri podatke i pokušaj ponovo.'),
        );
      },
    });
  }

  protected openDelete(): void {
    this.deleteOpen.set(true);
  }

  protected cancelDelete(): void {
    this.deleteOpen.set(false);
    this.deleteError.set(null);
    // Lozinka ne sme da ostane u formi posle zatvaranja.
    this.deleteForm.reset();
  }

  protected deleteAccount(): void {
    if (this.deleting() || !this.canDelete()) {
      return;
    }

    this.deleting.set(true);
    this.deleteError.set(null);

    // Uspeh ne vraća ništa u ovaj ekran: `deleteAccount` u servisu odjavljuje i
    // preusmerava na prijavu, jer ista putanja mora da isprazni token, keševe i sliku kao
    // i obična odjava. Zato ovde nema `next` — pisati u signal komponente koje više nema
    // izgleda kao da nešto radi.
    this.auth.deleteAccount(this.deleteForm.getRawValue()).subscribe({
      error: (err: unknown) => {
        this.deleting.set(false);
        this.deleteError.set(
          extractErrorMessage(err, 'Nalog nije obrisan. Proveri lozinku i pokušaj ponovo.'),
        );
      },
    });
  }

  /**
   * Odjava briše serije koje nisu poslate: sledeći nalog na telefonu ne sme da ih vidi. Zato se prvo pošalju, a ako
   * ne uspe, pita se.
   */
  protected async logout(): Promise<void> {
    if (this.setQueue.items().length === 0) {
      this.auth.logout();
      return;
    }

    this.loggingOut.set(true);
    const sent = await this.setQueue.flushWithin(LOGOUT_SEND_MS);
    this.loggingOut.set(false);
    if (sent) {
      this.auth.logout();
    } else {
      this.unsentSets.set(this.setQueue.items().length);
    }
  }

  protected discardSetsAndLogout(): void {
    this.setQueue.clearAccount();
    this.auth.logout();
  }

  protected cancelLogout(): void {
    this.unsentSets.set(null);
  }

  protected back(): void {
    void this.router.navigateByUrl('/profile');
  }
}

/** Razmak oko adrese se ne računa kao greška: pre slanja se ionako skida. */
function trimmedEmail(control: AbstractControl): ValidationErrors | null {
  return Validators.email({ value: String(control.value ?? '').trim() } as AbstractControl);
}

/** Nova lozinka i potvrda moraju da se poklope. */
function matchingPasswords(group: AbstractControl): ValidationErrors | null {
  const password = group.get('newPassword')?.value;
  const confirmation = group.get('confirmPassword')?.value;

  return password && confirmation && password !== confirmation ? { passwordMismatch: true } : null;
}
