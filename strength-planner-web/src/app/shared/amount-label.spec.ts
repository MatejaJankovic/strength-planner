import { OneRepMaxDto } from '../core/models/analytics.models';
import { MesocycleDto } from '../core/models/training.models';
import { setLabel, setsLine } from '../features/workout/sets-line';
import { amountLabel, prescriptionLabel } from './amount-label';
import { exercisesWithoutMax } from './exercises-without-max';

describe('jedinica serije u tekstu', () => {
  const hold = (seconds: number, weightKg = 0, bodyweightLoadKg = 0) => ({ weightKg, reps: 0, seconds, bodyweightLoadKg });

  it('propis i serija pišu sekunde kad je vežba na vreme, a inače ponavljanja', () => {
    expect(prescriptionLabel({ repRangeMin: 0, repRangeMax: 0, secondsMin: 30, secondsMax: 60 })).toBe('30–60 s');
    expect(prescriptionLabel({ repRangeMin: 0, repRangeMax: 0, secondsMin: 45, secondsMax: 45 })).toBe('45 s');
    expect(prescriptionLabel({ repRangeMin: 8, repRangeMax: 12, secondsMin: null, secondsMax: null })).toBe('8–12');
    expect(prescriptionLabel({ repRangeMin: 5, repRangeMax: 5 })).toBe('5');
    expect([amountLabel(hold(45)), amountLabel({ reps: 10, seconds: null }), amountLabel({ reps: 10 })]).toEqual(['45 s', '10', '10']);
  });

  it('serija na vreme bez tereta nema „0 kg“, a sa teretom ga ima', () => {
    expect([setLabel(hold(45)), setLabel(hold(45, 24)), setLabel(hold(45, 0, 80))]).toEqual(['45 s', '24 kg × 45 s', 'TM × 45 s']);
    expect(setLabel({ weightKg: 0, reps: 10, bodyweightLoadKg: 0 })).toBe('0 kg × 10');
    expect(setsLine([hold(45), hold(40)])).toBe('45 s, 40 s');
    expect(setsLine([hold(45, 24), hold(40, 24)])).toBe('24 kg × 45 s, 40 s');
    expect(setsLine([hold(45), hold(40, 24)])).toBe('45 s, 24 kg × 40 s');
  });

  it('vežba na vreme ne traži maksimum', () => {
    const plan = (exerciseId: string, exerciseType: string) => ({ exerciseId, exerciseName: exerciseId, exerciseType, isBodyweight: false });
    const block = {
      weeks: [{ sessions: [{ exercisePlans: [plan('Plank', 'Timed'), plan('Bench Press', 'Compound')] }] }],
    } as unknown as MesocycleDto;

    expect(exercisesWithoutMax(block, [] as OneRepMaxDto[]).map((exercise) => exercise.name)).toEqual(['Bench Press']);
  });
});
