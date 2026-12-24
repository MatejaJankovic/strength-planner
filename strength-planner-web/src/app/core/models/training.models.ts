/** Mora da prati Domain.Enums.Goal. */
export enum Goal {
  Strength = 0,
  Hypertrophy = 1,
  Maintenance = 2,
}

/** Kako se propis menja kroz nedelje bloka. */
/**
 * Ko odlucuje o broju serija u bloku. Mora da prati Domain.Enums.SetAllocation.
 *
 * Nula je zateceno ponasanje, pa planovi napravljeni pre uvodjenja izbora nastavljaju da
 * ciljaju volumen.
 */
export enum SetAllocation {
  TargetVolume = 0,
  FollowTemplate = 1,
}

export enum PeriodizationModel {
  Flat = 0,
  /** Klasičan linearan raspored (serije padaju); ostaje za blokove napravljene ranije. */
  Linear = 1,
  Inverse = 2,
  /** Linearan raspored iz priručnika: serije rastu, ponavljanja i rezerva padaju. */
  LinearRising = 3,
}

export interface MuscleContributionDto {
  muscleGroup: string;
  contribution: number;
}

export interface ExerciseDto {
  id: string;
  name: string;
  type: string;
  equipment: string;
  isCustom: boolean;
  /** Sopstvena vežba sklonjena iz ponude; u spisku ostaje zbog naziva u istoriji i šablonima. */
  isArchived: boolean;
  /** Sopstvena vežba je u nekom planu ili šablonu, pa joj se tip više ne menja. */
  isInUse: boolean;
  /** Korak koji se stvarno primenjuje (korisnicki override ili podrazumevani). */
  weightStepKg: number;
  /** Korak izveden iz sprave — vrednost na koju "Vrati podrazumevano" resetuje. */
  defaultWeightStepKg: number;
  isWeightStepOverridden: boolean;
  /** Vezba nosi deo telesne mase: maksimum se ne unosi rucno, procenjuje se iz serija. */
  isBodyweight: boolean;
  muscles: MuscleContributionDto[];
}

export interface UpdateWeightStepRequest {
  weightStepKg: number | null;
}

export interface CreateExerciseRequest {
  name: string;
  type: string;
  equipment: string;
  muscles: MuscleContributionDto[];
}

export interface WorkoutTemplateDayDto {
  name: string;
  exercises: string[];
}

export interface WorkoutTemplateDto {
  key: string;
  name: string;
  /** Šablon koji je korisnik sam sastavio; ne skraćuje se na nivo iskustva. */
  isCustom: boolean;
  /** Upozorenje o poznatom ograničenju šablona, ako ga ima. */
  note: string | null;
  /** Dani za blok hipertrofije. */
  days: WorkoutTemplateDayDto[];
  /**
   * Isti dani za blok snage: ugrađen šablon tamo daje najmanje dve složene vežbe po treningu.
   * Kod ličnog šablona isto što i `days`. Stariji server ga ne šalje.
   */
  strengthDays?: WorkoutTemplateDayDto[];
}

/**
 * Granice unosa za lični šablon. Prate Periodization i TrainingConstants na serveru;
 * šire granice ovde znače da korisnik unese broj koji mu propis nedelje tiho promeni.
 */
export const TEMPLATE_LIMITS = {
  maxTemplates: 20,
  maxDays: 7,
  maxExercisesPerDay: 12,
  minSets: 2,
  maxSets: 10,
  minReps: 3,
  /** Složena vežba: iznad 12 ponavljanja se iz serije ne procenjuje maksimum. */
  maxReps: 12,
  /** Izolacija sme i do 20, iako u ugrađenom šablonu nosi 8-12 kao i složena. */
  maxIsolationReps: 20,
  /** Opseg koji nova vežba dobija, kao u ugrađenom šablonu. */
  startMinReps: 8,
  startMaxReps: 12,
  /** Trajanje serije vežbe na vreme, u sekundama. */
  minSeconds: 5,
  maxSeconds: 600,
  /** Opseg koji nova vežba na vreme dobija, kao u bloku bez šablona. */
  holdMinSeconds: 30,
  holdMaxSeconds: 60,
} as const;

export interface CustomTemplateExerciseDto {
  exerciseId: string;
  exerciseName: string;
  sets: number;
  /** Oba 0 kad je vežba na vreme; tada je propis u `secondsMin` i `secondsMax`, inače su oni null. */
  repRangeMin: number;
  repRangeMax: number;
  secondsMin: number | null;
  secondsMax: number | null;
}

export interface CustomTemplateDayDto {
  name: string;
  exercises: CustomTemplateExerciseDto[];
}

export interface CustomTemplateDto {
  id: string;
  key: string;
  name: string;
  days: CustomTemplateDayDto[];
}

export interface SaveCustomTemplateExerciseDto {
  exerciseId: string;
  sets: number;
  /** Oba 0 kad je vežba na vreme; tada je propis u `secondsMin` i `secondsMax`, inače su oni null. */
  repRangeMin: number;
  repRangeMax: number;
  secondsMin: number | null;
  secondsMax: number | null;
}

export interface SaveCustomTemplateDayDto {
  name: string;
  exercises: SaveCustomTemplateExerciseDto[];
}

export interface SaveCustomTemplateRequest {
  name: string;
  days: SaveCustomTemplateDayDto[];
}

export interface MesocycleSummaryDto {
  id: string;
  name: string;
  goal: Goal;
  startDate: string;
  durationWeeks: number;
  periodizationModel: PeriodizationModel;
  isActive: boolean;
}

export interface MesocycleDto extends MesocycleSummaryDto {
  weeks: TrainingWeekDto[];
}

export interface TrainingWeekDto {
  id: string;
  weekNumber: number;
  isDeload: boolean;
  /** Deload uveden procenom umora, a ne planom. */
  isAutoDeload: boolean;
  /** Ocena umora izracunata iz ove nedelje (0 do 1.20); null dok nije zavrsena. */
  fatigueScore?: number | null;
  sessions: WorkoutSessionDto[];
}

/** Vežba koja sme da zameni planiranu za ostatak bloka (isti mišić, tip i propis). */
export interface ExerciseAlternativeDto {
  exerciseId: string;
  name: string;
  equipment: string;
  isCustom: boolean;
}

/** Vežba koja sme da se doda u dan bloka koji teče, sa mišićima koje direktno radi. */
export interface AddableExerciseDto {
  exerciseId: string;
  name: string;
  equipment: string;
  isCustom: boolean;
  primaryMuscles: string[];
}

/**
 * Šta sme da se doda u dan. `unavailable` je razlog zbog koga ništa ne sme (blok koji je već imao rasterećenje
 * zbog umora): stiže kao podatak, jer tekst greške iz servera u produkciji ne stiže do ekrana.
 */
export interface AddableExercisesDto {
  exercises: AddableExerciseDto[];
  unavailable?: string | null;
}

export interface WorkoutSessionDto {
  id: string;
  weekNumber: number;
  isDeload: boolean;
  isAutoDeload: boolean;
  /** Nedelja traži više od prošle: nije deload ni blok održavanja. Stiže samo uz jedan otvoren trening. */
  asksForMore?: boolean;
  dayLabel: string;
  /** Dan koji je plan dao treningu. */
  date?: string | null;
  /** Kad je završen trening stvarno odrađen; puni se samo uz plan. */
  doneAt?: string | null;
  status: 'Planned' | 'InProgress' | 'Completed' | 'Skipped' | string;
  /** Korisnikova beleška uz ovaj trening; može i na završenom i na preskočenom. */
  note?: string | null;
  exercisePlans: ExercisePlanDto[];
  /** Samo za završen trening: da li se još može ispraviti i kako se ispravka primenjuje. */
  correction?: SessionCorrectionDto | null;
}

export interface SessionCorrectionDto {
  canCorrect: boolean;
  /** `Recalculate`, ili `HistoryOnly` za trening završen pre beleženja rezultata po treningu. */
  mode: 'Recalculate' | 'HistoryOnly' | string;
  /** Zašto se ne može ispraviti: `NextWorkoutStarted` ili `NextBlockOpened`. */
  blockedBy?: string | null;
  /** Serije su menjane, a ispravka nije sačuvana. */
  revisionPending: boolean;
}

export interface SessionRevisionResultDto {
  result: CompleteSessionResultDto;
  previousFatigueScore?: number | null;
  fatigueScore?: number | null;
  /** Deload koji je ranije uveden ostaje, iako ispravljene serije ne bi dale toliki umor. */
  deloadKept: boolean;
}

export interface ExercisePlanDto {
  id: string;
  exerciseId: string;
  exerciseName: string;
  /** Vežba bloka koju je ova zamenila samo za ovaj trening („danas umesto …“), ili null. */
  replacedExerciseId?: string | null;
  replacedExerciseName?: string | null;
  order: number;
  /** Predlozeni broj radnih serija — propis pomeren ka ciljnoj zoni volumena, uz granicu po treningu. */
  targetSets: number;
  /** Broj serija koji propisuju nivo iskustva i periodizacija, pre balansiranja volumena. */
  prescribedSets: number;
  repRangeMin: number;
  repRangeMax: number;
  /** Propisano trajanje serije u sekundama. Kad stoji, opseg ponavljanja i RIR su 0. */
  secondsMin?: number | null;
  secondsMax?: number | null;
  targetRir: number;
  targetWeightKg?: number | null;
  /** Cilj je izračunat pri čitanju, a ne iz odrađenih serija istog dana prethodne nedelje. */
  targetWeightIsEstimate?: boolean;
  /** Uz `targetWeightIsEstimate`: prenet sa poslednje težine iste vežbe u bloku, ne iz maksimuma. */
  targetWeightIsCarried?: boolean;
  /** Prva serija ide do otkaza na propisanoj težini (kalibracija, poslednja trenažna nedelja). */
  isCalibration?: boolean;
  weightStepKg: number;
  /** Sprava: "Barbell", "Dumbbell", "Machine", "Cable", "Bodyweight". */
  equipment?: string;
  /** "Compound", "Isolation" ili "Timed"; ekran ga čita da zagrevanje i ploče predlaže samo uz složenu vežbu. */
  exerciseType?: string;
  /** Korisnikova beleška uz vežbu (podešavanje sprave...); prikazuje se pri svakom treningu te vežbe. */
  exerciseNote?: string | null;
  /**
   * Vezba nosi deo telesne mase, pa je `targetWeightKg` ono sto se DODAJE, a 0 znaci
   * „sopstvenom masom". Netacno i za vezbu sa telesnom masom kad profil nema unetu masu.
   */
  isBodyweight: boolean;
  /** Koliko kilograma telesne mase vezba nosi; 0 za spoljno opterecenje. */
  bodyweightLoadKg: number;
  setLogs: SetLogDto[];
  /** Ova vežba prošli put, za trening koji je pred lifterom; null za završen trening i vežbu koja nije rađena. */
  lastPerformance?: LastPerformanceDto | null;
}

/** Ista vežba prošli put, u završenom treningu (vidi `SetRepTargets` na serveru). */
export interface LastPerformanceDto {
  performedAt: string;
  sets: LastSetDto[];
  /** Težina koju su nosile sve serije, ili null kad se razlikuju. */
  commonLoadKg: number | null;
  /** Cilj ponavljanja po seriji danas, samo uz `commonLoadKg`; null kad su težine bile različite. */
  targetReps: number[] | null;
}

export interface LastSetDto {
  weightKg: number;
  reps: number;
  /** Trajanje u sekundama kad je serija na vreme; ponavljanja su tada 0. */
  seconds?: number | null;
  rir: number;
  isFailure: boolean;
  bodyweightLoadKg: number;
}

export interface SetLogDto {
  id: string;
  exercisePlanId: string;
  setNumber: number;
  weightKg: number;
  reps: number;
  /** Trajanje u sekundama kad je serija na vreme; ponavljanja su tada 0. */
  seconds?: number | null;
  rir: number;
  /** Serija izvucena do otkaza; RIR je tada uvek 0. */
  isFailure: boolean;
  /** Deo telesne mase koji je serija nosila, snimljen pri upisu; 0 za spoljno opterecenje. */
  bodyweightLoadKg: number;
  performedAt: string;
}

export interface AddSetLogRequest {
  weightKg: number;
  reps: number;
  /** Trajanje u sekundama kad je serija na vreme; ponavljanja su tada 0. */
  seconds: number | null;
  rir: number;
  isFailure: boolean;
  /** Id serije koji bira telefon: ponovljeno slanje nalazi seriju umesto da doda drugu. */
  id?: string;
  /** Vežba na kojoj je serija odrađena; server odbija ako je u međuvremenu zamenjena. */
  exerciseId?: string;
  /** Koliko je serija stara, za onu koja je čekala na telefonu. */
  ageSeconds?: number;
}

/** Zbir jednog treninga. */
export interface WorkoutTotalsDto {
  weekNumber: number;
  setCount: number;
  /** Tezina puta ponavljanja, sa delom telesne mase. */
  tonnageKg: number;
  /** Od prve do poslednje serije; null kad se iz serija ne vidi. */
  durationMinutes?: number | null;
}

/** Zasto je predlog manji od podignute tezine. */
export type LoadDropCause = 'Deload' | 'LighterPrescription' | 'HarderThanPlanned' | 'UnconfirmedRecord';

export interface CompleteSessionResultDto {
  sessionId: string;
  status: string;
  exercises: CompletedExerciseSummaryDto[];
  /** Zbir ovog treninga; null kad u njemu nema nijedne serije. */
  totals?: WorkoutTotalsDto | null;
  /** Poslednji odradjen trening istog dana u bloku; null kad ga nema i u deload nedelji. */
  previousTotals?: WorkoutTotalsDto | null;
  /** Nedelja sledeceg treninga ovog dana kad je deload; preskocen nije sledeci. */
  nextDeloadWeek?: number | null;
  /**
   * Predlozi serija koje je ovaj trening pomerio u treninzima koji u istoj nedelji tek
   * predstoje. Prazno kada nedelja i dalje pada u ciljnu zonu volumena.
   */
  volumeAdjustments: SetAdjustmentDto[];
  /** Popunjeno samo kada je ovaj trening zatvorio nedelju i pokrenuo deload. */
  autoDeload?: AutoDeloadDto | null;
  /** Popunjeno kada je ovaj trening zatvorio blok i otvorio sledeci iz plana. */
  nextBlock?: MacrocycleAdvanceDto | null;
}

/** Jedan predlog serija koji je balansiranje pomerilo: ka ciljnoj zoni nedelje, ili ispod granice po treningu. */
export interface SetAdjustmentDto {
  sessionId: string;
  /** Oznaka dana ciji je predlog promenjen, npr. "Push". */
  dayLabel: string;
  exerciseName: string;
  /** Predlog pre izmene — ono sto je korisnik do sada video. */
  fromSets: number;
  /** Predlog koji sada vazi. */
  toSets: number;
  /** Misicna grupa ciji volumen najbolje objasnjava izmenu. */
  muscle?: string | null;
  /** Sta je trazilo izmenu: nedeljni cilj, ili jedan trening sa previse serija tog misica. */
  reason?: 'WeeklyTarget' | 'SessionCeiling' | null;
}

export interface MacrocycleAdvanceDto {
  planName: string;
  blockOrder: number;
  blockCount: number;
  /** Cilj novog bloka ("Strength", "Hypertrophy" ili "Maintenance"). */
  goal: string;
  mesocycleId: string;
  mesocycleName: string;
}

export interface AutoDeloadDto {
  triggeredByWeek: number;
  deloadWeek: number;
  /** Ocena umora, 0 (odmoran) do 1.20 (svi signali na maksimumu, uz odgovor vežbača). */
  fatigueScore: number;
  /** Nedelja u kojoj je planirani deload otpao, jer mezociklus nosi samo jedan. */
  plannedDeloadReleasedWeek?: number | null;
}

export interface CompletedExerciseSummaryDto {
  exercisePlanId: string;
  exerciseId: string;
  exerciseName: string;
  /** Vezba na vreme: nema procenu ni racunat predlog, a tezina se prenosi. */
  isTimed?: boolean;
  e1Rm?: number | null;
  isPr: boolean;
  /** Upisane serije; 0 znaci da vezba nije odradjena. */
  setCount: number;
  usedWeightKg?: number | null;
  nextWeightKg?: number | null;
  weightChangeKg?: number | null;
  weightIncreased: boolean;
  /** Razlog kad je predlog manji od podignute tezine; null kad nije ili kad nista nije podignuto. */
  loadDropCause?: LoadDropCause | null;
  /** Vezba nosi deo telesne mase, pa su tezine iznad ono sto je DODATO. */
  isBodyweight: boolean;
  /** Koliko kilograma telesne mase vezba nosi; 0 za spoljno opterecenje. */
  bodyweightLoadKg: number;
  /** Pravilo je htelo manje od tela samog: predlog je 0 dodatnih, napredak ide kroz ponavljanja. */
  loadFloorReached: boolean;
}

export interface MacrocycleBlockDto {
  id: string;
  order: number;
  goal: Goal;
  periodizationModel: PeriodizationModel;
  setAllocation: SetAllocation;
  /** Koliko nedelja blok traje — zavisi od modela. */
  durationWeeks: number;
  templateKey: string;
  /** Naziv sablona za prikaz ("Push/Pull/Legs"), a ne kljuc. */
  templateName: string;
  /** Mezociklus generisan za ovaj blok; null dok blok nije dosao na red. */
  mesocycleId?: string | null;
  status: 'planned' | 'active' | 'completed' | string;
  completedSessions: number;
  /** Koliko je treninga preskočeno; ne ulazi u traku napretka, ali blok zatvara. */
  skippedSessions: number;
  totalSessions: number;
}

export interface MacrocycleDto {
  id: string;
  name: string;
  startDate: string;
  isActive: boolean;
  blocks: MacrocycleBlockDto[];
}

export interface CreateMacrocycleBlockDto {
  goal: Goal;
  templateKey: string;
  periodizationModel: PeriodizationModel;
  setAllocation: SetAllocation;
}

export interface CreateMacrocycleRequest {
  name: string;
  startDate: string;
  blocks: CreateMacrocycleBlockDto[];
}

/** Jedna stranica istorije treninga: završeni i preskočeni treninzi kroz sve planove. */
export interface TrainingHistoryDto {
  items: HistoryEntryDto[];
  total: number;
  page: number;
  pageSize: number;
}

export interface HistoryEntryDto {
  sessionId: string;
  status: 'Completed' | 'Skipped' | string;
  /** Kad je trening urađen; za preskočen trening nedelja u kojoj je bio planiran. */
  date: string;
  /** Neistinito kad je `date` izveden iz plana, pa ga ekran ne piše kao datum. */
  dateKnown: boolean;
  dayLabel: string;
  weekNumber: number;
  isDeload: boolean;
  planName: string;
  blockName: string;
  goal: 'Strength' | 'Hypertrophy' | 'Maintenance' | string;
  setCount: number;
  tonnageKg: number;
  exercises: string[];
  /** Korisnikova beleška uz trening. */
  note?: string | null;
}

/** Beleška kakva je sačuvana (bez okolnih razmaka), ili null kad je obrisana. */
export interface NoteDto {
  note: string | null;
}
