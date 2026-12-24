import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { extractErrorMessage } from '../../core/api/http-error';
import { AuthService } from '../../core/auth/auth.service';
import {
  AGE_MAX,
  AGE_MIN,
  DISPLAY_NAME_MAX_LENGTH,
  EMAIL_MAX_LENGTH,
  ExperienceLevel,
  HEIGHT_MAX_CM,
  HEIGHT_MIN_CM,
  PASSWORD_MAX_LENGTH,
  PASSWORD_MIN_LENGTH,
  REGISTRATION_STEP_COUNT,
  RegisterDto,
  Sex,
  UNCONFIRMED_ACCOUNT_DAYS,
  MAIL_COOLDOWN_MINUTES,
  MAIL_PER_HOUR,
  isPendingConfirmation,
} from '../../core/models/auth.models';
import { ChoiceList, ChoiceOption } from '../../shared/components/choice-list/choice-list';
import { MeasureInput } from '../../shared/components/measure-input/measure-input';
import { WizardShell } from '../../shared/components/wizard-shell/wizard-shell';
import { notBlank } from '../../shared/not-blank';

/** Koraci, redom. Vrednosti se nigde ne upisuju, pa smeju da se premeštaju. */
enum Step {
  Name,
  Credentials,
  Sex,
  Bodyweight,
  Height,
  Age,
  Experience,
}

/**
 * Vrednost kartice „Ne želim da navedem".
 *
 * Ne može da bude prazan string, jer `ChoiceList` prazno tumači kao „ništa nije
 * izabrano" i tada ne bi bilo razlike između neodgovorenog i odbijenog pitanja.
 */
const DECLINED_SEX = 'declined';

/** Polazne vrednosti mera. Klizač mora od nečega da krene, a prazan nema gde da stoji. */
const DEFAULT_BODYWEIGHT_KG = 75;
const DEFAULT_HEIGHT_CM = 175;
const DEFAULT_AGE = 25;

/**
 * Donja granica klizača za uzrast, namerno ispod najmanjeg uzrasta za nalog. Kada bi klizač stao na
 * toj granici, upisanih 14 bi se bez reči pretvorilo u 16 i nalog bi nastao; ovako odgovor ostaje
 * kakav jeste, a korak ne pušta dalje i kaže zašto.
 */
const AGE_INPUT_MIN = 10;

/**
 * Registracija kao niz ekrana, po jedno pitanje na svakom.
 *
 * Nalog nastaje tek posle poslednjeg pitanja, jednim zahtevom: dok se odgovori drže u
 * pregledaču, odustajanje na petom ekranu ne ostavlja nalog sa pola profila koji korisnik
 * ne može ni da dovrši ni da obriše. Cena je što se zauzet email vidi tek na kraju — zato
 * je taj korak drugi po redu, da se do njega dođe u dva dodira.
 *
 * Osmi i poslednji korak — unos maksimuma (1RM) — ne stoji ovde nego na `/onboarding`.
 * Traži katalog vežbi sa servera, dakle postojeći token, pa mora da bude posle
 * registracije; a da je ostao na ovoj ruti, osvežavanje stranice tokom njega vraćalo bi
 * već prijavljenog korisnika na prvo pitanje čarobnjaka. Traka napretka je ista na oba
 * ekrana jer oba čitaju `REGISTRATION_STEP_COUNT`.
 */
@Component({
  selector: 'app-register-wizard',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatIconModule,
    WizardShell,
    ChoiceList,
    MeasureInput,
  ],
  templateUrl: './register-wizard.html',
  styleUrl: './register-wizard.scss',
})
export class RegisterWizard {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Server šalje poštu: nov nalog potvrđuje adresu, a lozinka može da se postavi ponovo. */
  protected readonly emailEnabled = signal<boolean | null>(null);

  /** Adresa na koju je poslat link za potvrdu; tada čarobnjak ustupa mesto poruci o tome. */
  protected readonly pendingEmail = signal<string | null>(null);
  protected readonly resent = signal(false);
  protected readonly unconfirmedDays = UNCONFIRMED_ACCOUNT_DAYS;
  protected readonly cooldownMinutes = MAIL_COOLDOWN_MINUTES;
  protected readonly messagesPerHour = MAIL_PER_HOUR;

  constructor() {
    // Bez odgovora se napomena o oporavku lozinke ne prikazuje.
    this.auth.options().subscribe({
      next: (options) => this.emailEnabled.set(options.emailEnabled),
      error: () => undefined,
    });
  }

  protected readonly Step = Step;
  protected readonly stepCount = REGISTRATION_STEP_COUNT;

  protected readonly step = signal(Step.Name);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly showPassword = signal(false);

  protected readonly passwordMinLength = PASSWORD_MIN_LENGTH;
  protected readonly displayNameMaxLength = DISPLAY_NAME_MAX_LENGTH;
  protected readonly heightMin = HEIGHT_MIN_CM;
  protected readonly heightMax = HEIGHT_MAX_CM;
  protected readonly ageMin = AGE_MIN;
  protected readonly ageMax = AGE_MAX;
  protected readonly ageInputMin = AGE_INPUT_MIN;

  /**
   * Klizač uvek ima vrednost, pa se „ne želim da navedem" za visinu pamti odvojeno. Ostaje i kada se
   * kroz korak prođe ponovo (povratak unazad ili odbijen email); gasi ga samo korisnik, istim dugmetom
   * ili pomeranjem visine.
   */
  protected readonly heightDeclined = signal(false);

  protected readonly tooYoung = computed(() => {
    this.formValue();
    return this.form.controls.age.value < AGE_MIN;
  });

  /**
   * Poslednja ponuda je izričito odbijanje odgovora.
   *
   * Bez nje se izbor ne može poništiti: kartice samo postavljaju vrednost, pa ko jednom
   * dodirne „Muški" nema više načina da se vrati na neizjašnjeno. Pol je na serveru
   * nullable upravo zato da sme da se ne navede, pa bi ekran bez ove ponude bio stroži
   * od podatka koji čuva.
   */
  protected readonly sexOptions: ReadonlyArray<ChoiceOption> = [
    { value: String(Sex.Male), label: 'Muški', icon: 'male' },
    { value: String(Sex.Female), label: 'Ženski', icon: 'female' },
    { value: DECLINED_SEX, label: 'Ne želim da navedem', icon: 'do_not_disturb_on' },
  ];

  protected readonly experienceOptions: ReadonlyArray<ChoiceOption> = [
    { value: String(ExperienceLevel.Beginner), label: 'Početnik', hint: '0-1 godina' },
    { value: String(ExperienceLevel.Intermediate), label: 'Srednji nivo', hint: '1-3 godine' },
    { value: String(ExperienceLevel.Advanced), label: 'Napredni', hint: '3+ godine' },
  ];

  /**
   * Sva pitanja u jednoj formi, iako se prikazuju jedno po jedno.
   *
   * Odvojene forme po koraku bi značile da povratak na raniji korak gubi odgovor, a
   * povratak je na ovom toku očekivan koliko i napredovanje.
   */
  protected readonly form = this.fb.nonNullable.group({
    displayName: [
      '',
      [notBlank, Validators.maxLength(DISPLAY_NAME_MAX_LENGTH)],
    ],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(EMAIL_MAX_LENGTH)]],
    password: [
      '',
      [
        notBlank,
        Validators.minLength(PASSWORD_MIN_LENGTH),
        Validators.maxLength(PASSWORD_MAX_LENGTH),
      ],
    ],
    sex: [''],
    bodyweightKg: [DEFAULT_BODYWEIGHT_KG],
    heightCm: [DEFAULT_HEIGHT_CM],
    age: [DEFAULT_AGE],
    experienceLevel: ['', [Validators.required]],
    // Nikad unapred čekirano: pristanak mora da bude radnja korisnika.
    privacyConsent: [false, [Validators.requiredTrue]],
    // Zamka za automate: sakrivena je u prikazu, pa je kod čoveka uvek prazna.
    website: [''],
  });

  /**
   * Vrednost forme kao signal.
   *
   * `computed` prati samo signale, a `AbstractControl.valid` nije signal — bez ovoga se
   * `canContinue` izračuna jednom, na praznoj formi, i ostane `false` zauvek. Ovo se ne
   * vidi u testu forme nego tek na ekranu: dugme „Nastavi" nikada ne oživi, ma šta se
   * ukucalo. Merljivo je i bilo je izmereno — prvi prolaz kroz čarobnjaka je stao na
   * prvom pitanju.
   *
   * Vrednost se ne čita; služi samo da uspostavi zavisnost. Svi validatori su sinhroni i
   * izvedeni iz vrednosti, pa je `valueChanges` dovoljan okidač i za promenu validnosti.
   */
  private readonly formValue = toSignal(this.form.valueChanges, {
    initialValue: this.form.getRawValue(),
  });

  protected readonly title = computed(() => {
    switch (this.step()) {
      case Step.Name:
        return 'Kako da te zovemo?';
      case Step.Credentials:
        return 'Napravi nalog';
      case Step.Sex:
        return 'Koji je tvoj pol?';
      case Step.Bodyweight:
        return 'Kolika ti je telesna masa?';
      case Step.Height:
        return 'Koliko si visok?';
      case Step.Age:
        return 'Koliko imaš godina?';
      case Step.Experience:
        return 'Koliko dugo treniraš?';
    }
  });

  protected readonly subtitle = computed(() => {
    switch (this.step()) {
      case Step.Name:
        return 'Korisničko ime koje stoji na tvom profilu.';
      case Step.Credentials:
        return null;
      case Step.Sex:
        return null;
      case Step.Bodyweight:
        return 'Ulazi u opterećenje vežbi sa sopstvenom masom, kao što je zgib. Kasnije je menjaš na profilu.';
      case Step.Height:
        return null;
      case Step.Age:
        return `Nalog mogu da imaju osobe sa navršenih ${AGE_MIN} godina.`;
      case Step.Experience:
        return 'Ovo bira koliko serija i koliko težak plan dobijaš na početku.';
    }
  });

  /**
   * Da li tekući korak sme da propusti dalje.
   *
   * Pol i visina nemaju uslov: opcioni su na serveru, pa bi uslov ovde značio da ekran
   * traži više nego što je potrebno.
   */
  protected readonly canContinue = computed(() => {
    // Čitanje uspostavlja zavisnost od forme; vrednost sama po sebi ovde ne treba.
    this.formValue();
    const controls = this.form.controls;

    switch (this.step()) {
      case Step.Name:
        return controls.displayName.valid;
      case Step.Credentials:
        return controls.email.valid && controls.password.valid;
      case Step.Experience:
        return controls.experienceLevel.valid && controls.privacyConsent.valid;
      case Step.Age:
        return !this.tooYoung();
      case Step.Sex:
      case Step.Bodyweight:
      case Step.Height:
        return true;
    }
  });

  protected readonly continueLabel = computed(() =>
    this.step() === Step.Experience
      ? this.submitting()
        ? 'Pravim nalog…'
        : 'Napravi nalog'
      : 'Nastavi',
  );

  protected togglePassword(): void {
    this.showPassword.update((value) => !value);
  }

  protected setSex(value: string): void {
    this.form.controls.sex.setValue(value);
  }

  protected setExperience(value: string): void {
    this.form.controls.experienceLevel.setValue(value);
  }

  protected setBodyweight(value: number): void {
    this.form.controls.bodyweightKg.setValue(value);
  }

  protected setHeight(value: number): void {
    this.heightDeclined.set(false);
    this.form.controls.heightCm.setValue(value);
  }

  protected setAge(value: number): void {
    this.form.controls.age.setValue(value);
  }

  protected back(): void {
    this.error.set(null);

    if (this.step() === Step.Name) {
      void this.router.navigateByUrl('/login');
      return;
    }

    this.step.update((step) => step - 1);
  }

  protected next(): void {
    if (this.submitting()) {
      return;
    }

    if (!this.canContinue()) {
      this.markCurrentStepTouched();
      return;
    }

    if (this.step() === Step.Experience) {
      this.register();
      return;
    }

    this.advance();
  }

  protected toggleHeightSkip(): void {
    if (this.heightDeclined()) {
      this.heightDeclined.set(false);
      return;
    }

    this.heightDeclined.set(true);
    this.advance();
  }

  private advance(): void {
    this.error.set(null);
    this.step.update((step) => step + 1);
  }

  protected resendConfirmation(): void {
    const email = this.pendingEmail();
    if (!email) {
      return;
    }

    this.error.set(null);
    this.resent.set(false);
    this.auth.resendConfirmation(email).subscribe({
      next: () => this.resent.set(true),
      error: (err: unknown) =>
        this.error.set(extractErrorMessage(err, 'Poruka nije zatražena. Pokušaj ponovo.')),
    });
  }

  private register(): void {
    const raw = this.form.getRawValue();
    const dto: RegisterDto = {
      email: raw.email.trim(),
      password: raw.password,
      displayName: raw.displayName.trim(),
      sex: raw.sex === '' || raw.sex === DECLINED_SEX ? null : (Number(raw.sex) as Sex),
      age: raw.age,
      bodyweightKg: raw.bodyweightKg,
      heightCm: this.heightDeclined() ? null : raw.heightCm,
      experienceLevel: Number(raw.experienceLevel) as ExperienceLevel,
      privacyConsent: raw.privacyConsent,
      website: raw.website ? raw.website : null,
    };

    this.submitting.set(true);
    this.error.set(null);

    this.auth.register(dto).subscribe({
      next: (response) => {
        this.submitting.set(false);
        if (isPendingConfirmation(response)) {
          this.pendingEmail.set(dto.email);
          return;
        }

        // Osmi korak je na svojoj ruti; `wizard=1` mu kaže da nosi opremu čarobnjaka
        // (traku napretka i dugme „Nastavi na plan") umesto svog samostalnog zaglavlja.
        void this.router.navigate(['/onboarding'], { queryParams: { wizard: 1 } });
      },
      error: (err: unknown) => {
        this.submitting.set(false);
        this.error.set(
          extractErrorMessage(
            err,
            'Registracija nije uspela. Proveri podatke i pokušaj ponovo.',
          ),
        );

        // Nazad na email i lozinku.
        //
        // Server iz principa ne kaže zašto je odbio — zauzet email i uhvaćen automat
        // moraju da izgledaju isto, inače odgovor postaje spisak postojećih naloga. Ali
        // oba uzroka žive na ovom koraku, i to je jedini korak čiji sadržaj korisnik može
        // da promeni da bi prošao. Ostavljanje na sedmom koraku znači poruku koju ne može
        // ni da razume ni da ispravi — tako je i prijavljeno iz stvarne upotrebe.
        this.step.set(Step.Credentials);
      },
    });
  }

  /**
   * Greške se pokazuju tek kad korisnik pokuša dalje.
   *
   * Označavanje cele forme bi obojilo i pitanja do kojih se još nije stiglo, pa bi
   * korisnik na prvom ekranu video crveno na poljima koja nije ni video.
   */
  private markCurrentStepTouched(): void {
    const controls = this.form.controls;

    switch (this.step()) {
      case Step.Name:
        controls.displayName.markAsTouched();
        break;
      case Step.Credentials:
        controls.email.markAsTouched();
        controls.password.markAsTouched();
        break;
      case Step.Experience:
        controls.experienceLevel.markAsTouched();
        controls.privacyConsent.markAsTouched();
        break;
      default:
        break;
    }
  }
}
