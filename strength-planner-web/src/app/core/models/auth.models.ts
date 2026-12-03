/** Mora da prati PasswordPolicy.MinimumLength na serveru. */
export const PASSWORD_MIN_LENGTH = 10;

/**
 * Mora da prati PasswordPolicy.MaximumLength na serveru.
 *
 * Bez ove granice ovde korisnik koji nalepi dugu lozinku iz menadžera lozinki prođe svaku
 * proveru u pregledaču pa dobije goli 400 sa servera, bez označenog polja.
 */
export const PASSWORD_MAX_LENGTH = 128;

/** Mora da prati EmailPolicy.MaximumLength na serveru. */
export const EMAIL_MAX_LENGTH = 256;

/** Mora da prati ProfilePolicy.DisplayNameMaximumLength na serveru. */
export const DISPLAY_NAME_MAX_LENGTH = 64;

/** Mora da prati ProfilePolicy.MinimumHeightCm na serveru. */
export const HEIGHT_MIN_CM = 100;

/** Mora da prati ProfilePolicy.MaximumHeightCm na serveru. */
export const HEIGHT_MAX_CM = 250;

/** Mora da prati ProfilePolicy.MinimumAge na serveru. */
export const AGE_MIN = 16;

/** Mora da prati ProfilePolicy.MaximumAge na serveru. */
export const AGE_MAX = 100;

/**
 * Ukupan broj koraka registracije: sedam pitanja u čarobnjaku plus unos maksimuma.
 *
 * Stoji ovde zato što ga čitaju dva ekrana na dve rute — `/register` i `/onboarding` —
 * a traka napretka mora da pokazuje isti ukupan broj na oba. Da svaki ekran drži svoj,
 * poslednji korak bi pisao „8 od 8" ili „1 od 1" u zavisnosti od toga koji je zaboravljen.
 */
export const REGISTRATION_STEP_COUNT = 8;

/** Mora da prati ImageFormat.MaximumSizeBytes na serveru. */
export const AVATAR_MAX_BYTES = 2 * 1024 * 1024;

/**
 * Tipovi koje server prihvata. Stoji i u `accept` atributu birača fajla, ali to je samo
 * predlog pregledaču — pravu odluku donosi server iz bajtova, ne iz ovog spiska.
 */
export const AVATAR_ACCEPTED_TYPES = 'image/jpeg,image/png,image/webp';

/**
 * Reč koju korisnik mora da otkuca da bi nalog bio obrisan.
 *
 * Mora da prati AccountDeletionPolicy.ConfirmationWord na serveru. Kada se raziđu, ekran
 * traži jedno a server drugo i brisanje prestaje da radi bez poruke o tome zašto.
 */
export const ACCOUNT_DELETION_WORD = 'OBRIŠI';

export interface RegisterDto {
  email: string;
  password: string;
  /** Ime koje stoji na profilu. Registracija ga traži; izmena profila ne. */
  displayName: string;
  sex?: Sex | null;
  age: number;
  bodyweightKg: number;
  heightCm?: number | null;
  experienceLevel: ExperienceLevel;
  /** Izričit pristanak na obradu podataka; server bez njega ne pravi nalog. */
  privacyConsent: boolean;
  /**
   * Zamka za automate — vidi RegisterDto.Website na serveru. Polje je sakriveno, pa je
   * kod čoveka uvek prazno; popunjeno znači da formular nije popunio čovek.
   */
  website?: string | null;
}

export interface LoginDto {
  email: string;
  password: string;
}

export interface AuthResponseDto {
  userId: string;
  email: string;
  token: string;
  expiresAt: string;
  /** Renews `token` once it expires. Replaced by the server on every use. */
  refreshToken: string;
}

/** Odgovor registracije kada adresu prvo treba potvrditi preko linka iz poruke. */
export interface RegistrationPendingDto {
  confirmationRequired: true;
}

export type RegisterResponse = AuthResponseDto | RegistrationPendingDto;

export function isPendingConfirmation(response: RegisterResponse): response is RegistrationPendingDto {
  return 'confirmationRequired' in response;
}

/** Šta ekrani za prijavu smeju da ponude na ovom serveru. */
export interface AuthOptionsDto {
  /** Server šalje poštu: postoji nova lozinka preko emaila, a nov nalog potvrđuje adresu. */
  emailEnabled: boolean;
  /** Server zna svoju adresu, pa se može prijaviti otiskom ili licem (passkey). */
  passkeysEnabled?: boolean;
}

/** Najduži naziv uređaja; isto kao na serveru. */
export const PASSKEY_NAME_MAX_LENGTH = 64;

export interface PasskeyOptionsDto {
  requestId: string;
  /** WebAuthn opcije kao JSON. */
  optionsJson: string;
}

export interface PasskeyAnswerDto {
  requestId: string;
  credentialJson: string;
}

export interface PasskeyDto {
  id: string;
  name: string;
  createdAt: string;
}

/** Dve vrednosti koje nosi link iz poruke. */
export interface MailLinkDto {
  userId: string;
  token: string;
}

export interface ResetPasswordDto extends MailLinkDto {
  newPassword: string;
}

/** Potvrda adrese: link i lozinka naloga. */
export interface ConfirmEmailDto extends MailLinkDto {
  password: string;
}

export interface ConfirmedEmailDto {
  email: string;
}

/** Mora da prati AccountMailPolicy na serveru. */
export const PASSWORD_RESET_HOURS = 1;
export const UNCONFIRMED_ACCOUNT_DAYS = 7;
export const MAIL_COOLDOWN_MINUTES = 2;
export const MAIL_PER_HOUR = 3;

/**
 * Koliko sati važi link za promenu adrese. Mora da prati AccountMailPolicy na serveru; poruke na
 * ekranima kažu „sata", pa se pri promeni broja proverava i taj oblik reči.
 */
export const EMAIL_CHANGE_HOURS = 24;

export interface ChangeEmailDto {
  newEmail: string;
  currentPassword: string;
}

/** Potvrda nove adrese: link i lozinka naloga. Isto telo kao potvrda adrese pri registraciji. */
export type ConfirmEmailChangeDto = ConfirmEmailDto;

export interface ChangePasswordDto {
  currentPassword: string;
  newPassword: string;
}

export interface CurrentUserDto {
  id: string;
  email: string;
  /** Null za naloge napravljene pre uvođenja imena — ekrani padaju nazad na email. */
  displayName?: string | null;
  sex?: Sex | string | null;
  age?: number | null;
  bodyweightKg?: number | null;
  heightCm?: number | null;
  experienceLevel?: string | null;
  /** Da li nalog ima sliku profila; same bajtove treba tražiti sa GET /auth/avatar. */
  hasAvatar?: boolean;
  /**
   * Zamaskirana nova adresa (npr. „j***@gmail.com") dok promena čeka potvrdu, inače null. Cela
   * adresa se ne šalje nazad: ekran je ne treba, a ko ima otvoren nalog ne mora da je vidi.
   */
  pendingEmailMasked?: string | null;
}

/**
 * Naslov profila: ime ako ga nalog ima, inače email.
 *
 * Stoji ovde, a ne u komponenti, jer ga čitaju i pregled profila i ekran za izmenu. Kada
 * je bio prepisan u oba, pravilo „prazno ili samo razmak pada na email" postojalo je
 * dvaput, a test ga je pokrivao na jednom mestu.
 */
export function profileTitle(user: CurrentUserDto | null): string {
  return user?.displayName?.trim() || user?.email || '';
}

/** Slovo u krugu kada slike nema — prvo slovo naslova, veliko. */
export function profileInitial(user: CurrentUserDto | null): string {
  return profileTitle(user).charAt(0).toLocaleUpperCase('sr');
}

export enum ExperienceLevel {
  Beginner = 0,
  Intermediate = 1,
  Advanced = 2,
}

/**
 * Mora da prati Domain.Enums.Sex na serveru.
 *
 * Bio je slobodan string na obe strane, pa su se registracija ("male"/"female") i profil
 * ("M"/"F") razišli i izabrani pol se na profilu nije prikazivao.
 */
export enum Sex {
  Male = 0,
  Female = 1,
}

/**
 * Jedini spisak ponuđenih polova. Registracija i profil su svaki imali svoj, pa su se
 * razišli; dok ga oba ekrana čitaju odavde, to više ne može da se ponovi.
 */
export const SEX_OPTIONS: ReadonlyArray<{ value: Sex; label: string }> = [
  { value: Sex.Male, label: 'Muški' },
  { value: Sex.Female, label: 'Ženski' },
];

export interface DeleteAccountDto {
  currentPassword: string;
  confirmation: string;
}

export interface UpdateProfileDto {
  displayName?: string | null;
  sex?: Sex | null;
  age: number;
  bodyweightKg: number;
  heightCm?: number | null;
  experienceLevel: ExperienceLevel;
}
