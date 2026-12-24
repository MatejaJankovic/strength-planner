import { equipmentLabel, inMuscleOrder, muscleLabel, workoutDayName } from './domain-labels';

describe('nazivi sa servera', () => {
  it('mišići i oprema se pišu na srpskom, a nepoznata vrednost kakva je stigla', () => {
    expect(['Chest', 'Upper Back', 'Hamstrings', 'Neck'].map(muscleLabel)).toEqual(['Grudi', 'Gornja leđa', 'Zadnja loža', 'Neck']);
    expect(['Barbell', 'Bodyweight', 'Kettlebell'].map(equipmentLabel)).toEqual(['Šipka', 'Telesna masa', 'Kettlebell']);
  });

  it('glave istog mišića stoje jedna do druge, a nepoznata grupa na kraju', () => {
    const sorted = inMuscleOrder(['Neck', 'Upper Back', 'Biceps', 'Chest', 'Lats'], (name) => name);

    expect(sorted).toEqual(['Chest', 'Lats', 'Upper Back', 'Biceps', 'Neck']);
  });

  it('prevodi samo dan ugrađenog šablona, ne i ime koje je dao vežbač', () => {
    expect(['Day A', 'Upper A', 'Push', 'Day off', 'Day AB', 'My Day A'].map(workoutDayName)).toEqual([
      'Dan A',
      'Upper A',
      'Push',
      'Day off',
      'Day AB',
      'My Day A',
    ]);
  });
});
