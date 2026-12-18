import { ExercisePlanDto } from '../../core/models/training.models';
import { currentExercisePlanId } from './current-exercise';

describe('currentExercisePlanId', () => {
  // Samo polja koja pravilo čita: id, upisane serije i predlog serija.
  const plan = (id: string, sets: number, targetSets = 4) =>
    ({ id, targetSets, setLogs: Array.from({ length: sets }, () => ({})) }) as unknown as ExercisePlanDto;

  it('opens the first exercise before any set is logged', () => {
    expect(currentExercisePlanId('Planned', [plan('a', 0), plan('b', 0)])).toBe('a');
    expect(currentExercisePlanId('InProgress', [plan('a', 0), plan('b', 0)])).toBe('a');
  });

  it('keeps the exercise being worked open until its sets are done', () => {
    expect(currentExercisePlanId('InProgress', [plan('a', 2), plan('b', 0)])).toBe('a');
  });

  it('moves on to the next exercise once the sets are done', () => {
    expect(currentExercisePlanId('InProgress', [plan('a', 4), plan('b', 0), plan('c', 0)])).toBe('b');
  });

  it('does not reopen an exercise the lifter stopped short of, while a later one is under way', () => {
    // Tri serije od četiri na prvoj, pa druga do kraja: sledeća je treća, ne prva.
    expect(currentExercisePlanId('InProgress', [plan('a', 3), plan('b', 4), plan('c', 0)])).toBe('c');
  });

  it('goes back to an earlier exercise only when nothing after the last one worked is left', () => {
    expect(currentExercisePlanId('InProgress', [plan('a', 0), plan('b', 4), plan('c', 4)])).toBe('a');
    expect(currentExercisePlanId('InProgress', [plan('a', 4), plan('b', 2), plan('c', 4)])).toBe('b');
  });

  it('counts an extra set as done, not as missing', () => {
    expect(currentExercisePlanId('InProgress', [plan('a', 5), plan('b', 0)])).toBe('b');
  });

  it('opens nothing when every exercise has its sets', () => {
    expect(currentExercisePlanId('InProgress', [plan('a', 4), plan('b', 4)])).toBeNull();
  });

  it('opens nothing on a finished or skipped workout', () => {
    expect(currentExercisePlanId('Completed', [plan('a', 2), plan('b', 0)])).toBeNull();
    expect(currentExercisePlanId('Skipped', [plan('a', 0)])).toBeNull();
  });
});
