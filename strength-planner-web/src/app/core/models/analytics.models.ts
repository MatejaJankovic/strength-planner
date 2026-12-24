import { LastSetDto } from './training.models';

export interface VolumeItemDto {
  muscle: string;
  /** Stimulativne serije: doprinos svake serije skaliran blizinom otkaza. */
  sets: number;
  mev: number;
  /** Maksimalni adaptivni volumen — naucena granica, i cilj osnovne nedelje. */
  mav: number;
  mrv: number;
  /**
   * Cilj koji gadja izabrana nedelja: MAV pomeren koliko i propis, i spusten kod bloka
   * snage. Null u deload nedelji i za misic koji ta nedelja ne trenira.
   */
  weekTargetSets: number | null;
  /** True kada je izabrana nedelja rasterecenje. */
  isDeloadWeek: boolean;
  /** Populaciona seed granica — vrednost na koju reset vraca. */
  defaultMev: number;
  defaultMav: number;
  defaultMrv: number;
  /** True kada su granice naucene iz korisnikovog odgovora na volumen. */
  isPersonal: boolean;
  status: 'below' | 'optimal' | 'above';
}

export interface E1rmPointDto {
  valueKg: number;
  recordedAt: string;
  /** Vrednost je uneta ručno, a ne izračunata iz serije. */
  isTyped: boolean;
}

/** Vežba koja ima bar jedan maksimum; stižu od poslednje rađene. */
export interface E1rmExerciseDto {
  exerciseId: string;
  exercise: string;
}

export interface PersonalRecordDto {
  exerciseId: string;
  exercise: string;
  bestE1Rm?: number | null;
  bestE1RmAt?: string | null;
  /** Najbolji maksimum je unet ručno: tog dana je upisan, a ne podignut. */
  bestE1RmIsTyped: boolean;
  bestWeight?: number | null;
  bestWeightAt?: string | null;
  /** Vezba nosi deo telesne mase, pa su oba rekorda UKUPNO opterecenje (telo + dodato). */
  isBodyweight: boolean;
}

export interface OneRepMaxDto {
  id: string;
  exerciseId: string;
  exercise: string;
  valueKg: number;
  source: 'Manual' | 'Estimated' | string;
  recordedAt: string;
  /**
   * Maksimum od koga plan polazi je stariji od prozora (56 dana): izabran je zato što
   * novijeg nema. Server je jedini koji zna prozor, pa ovo nije računica u komponenti.
   */
  isOutsideLookback?: boolean;
}

/**
 * Test-serija iz koje sistem procenjuje maksimum. Epley ostaje na serveru - formula je
 * trenažno pravilo i ne sme da ima drugu kopiju u komponenti.
 */
export interface CreateOneRepMaxFromSetRequest {
  exerciseId: string;
  weightKg: number;
  reps: number;
  rir: number;
}

export interface CreateOneRepMaxRequest {
  exerciseId: string;
  valueKg: number;
}

export interface WeeklyTonnageDto {
  weekNumber: number;
  isDeload: boolean;
  tonnageKg: number;
}

/** Tonaža i serije po kalendarskim nedeljama kroz sve planove i blokove, od najstarije nedelje. */
export interface TrendDto {
  weeks: TrendWeekDto[];
  /** Mišići koji su trenirani u opsegu, po imenu. */
  muscles: string[];
}

export interface TrendWeekDto {
  /** Ponedeljak nedelje, ponoć po UTC-u. */
  weekStart: string;
  tonnageKg: number;
  sets: number;
  /** Serije koje se broje u volumen, sa istim kreditom kao ekran nedeljnog volumena. */
  stimulativeSets: number;
  stimulativeSetsByMuscle: Record<string, number>;
  blockName?: string | null;
  planName?: string | null;
  isDeload: boolean;
  /** Prva nedelja bloka u prikazanom opsegu. */
  blockStarts: boolean;
}

/** Sta je jedan blok doneo. */
export interface BlockSummaryDto {
  mesocycleId: string;
  name: string;
  isFinished: boolean;
  /** Plan ima jos blokova posle ovog. */
  hasNextBlock: boolean;
  completedSessions: number;
  skippedSessions: number;
  totalSessions: number;
  setCount: number;
  tonnageKg: number;
  exercises: BlockExerciseProgressDto[];
  /** Koliko vezbi nema dve uporedive serije. */
  notComparable: number;
  records: BlockRecordDto[];
}

/** Dve uporedive serije iz dve najudaljenije nedelje bloka koje ih imaju. */
export interface BlockExerciseProgressDto {
  exerciseId: string;
  exercise: string;
  firstWeek: number;
  first: LastSetDto;
  lastWeek: number;
  last: LastSetDto;
  changePercent: number;
}

export interface BlockRecordDto {
  exerciseId: string;
  exercise: string;
  valueKg: number;
  /** Najveci maksimum do te serije. */
  previousKg: number;
}
