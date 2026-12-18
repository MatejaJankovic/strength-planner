import { joinNames, untouchedExercises } from './finish-check';

describe('untouchedExercises', () => {
  const plan = (exerciseName: string, sets: number) => ({
    exerciseName,
    setLogs: Array.from({ length: sets }, () => ({}) as never),
  });

  it('names the exercises with no set while others have sets', () => {
    expect(untouchedExercises([plan('Bench Press', 3), plan('Barbell Curl', 0), plan('Face Pull', 0)])).toEqual([
      'Barbell Curl',
      'Face Pull',
    ]);
  });

  it('says nothing when every exercise has a set, or when none has', () => {
    expect(untouchedExercises([plan('Bench Press', 3), plan('Barbell Curl', 1)])).toEqual([]);
    expect(untouchedExercises([plan('Bench Press', 0), plan('Barbell Curl', 0)])).toEqual([]);
  });
});

describe('joinNames', () => {
  it('lists names the way they are said', () => {
    expect(joinNames(['A'])).toBe('A');
    expect(joinNames(['A', 'B'])).toBe('A i B');
    expect(joinNames(['A', 'B', 'C'])).toBe('A, B i C');
  });
});
