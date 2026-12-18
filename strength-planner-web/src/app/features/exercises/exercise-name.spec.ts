import { EXERCISE_NAME_MAX_LENGTH, exerciseNameProblem } from './exercise-name';

describe('exerciseNameProblem', () => {
  const catalogue = ['Back Squat', 'Hack Squat'];

  it('asks for a name when there is none, also when only spaces were typed', () => {
    expect(exerciseNameProblem('', catalogue)).toBe('Unesi naziv vežbe.');
    expect(exerciseNameProblem('   ', catalogue)).toBe('Unesi naziv vežbe.');
  });

  it('names the limit and the length for a name that is too long', () => {
    const tooLong = 'a'.repeat(EXERCISE_NAME_MAX_LENGTH + 1);

    expect(exerciseNameProblem(tooLong, catalogue)).toBe(
      'Naziv može da ima najviše 128 znakova, a ovaj ima 129.',
    );
  });

  it('measures the name the server receives, without surrounding spaces', () => {
    const atTheLimit = `  ${'a'.repeat(EXERCISE_NAME_MAX_LENGTH)}  `;

    expect(exerciseNameProblem(atTheLimit, catalogue)).toBeNull();
  });

  it('says which exercise already has the name, ignoring case', () => {
    expect(exerciseNameProblem('  back squat ', catalogue)).toBe('Vežba „Back Squat“ već postoji u katalogu.');
  });

  it('accepts a new name', () => {
    expect(exerciseNameProblem('Front Squat', catalogue)).toBeNull();
  });
});
