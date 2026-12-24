import { describe, expect, it } from 'vitest';
import { Goal } from '../../core/models/training.models';
import { templateDaysFor } from './template-days';

const hypertrophy = [{ name: 'Upper A', exercises: ['Bulgarian Split Squat', 'Leg Press'] }];
const strength = [{ name: 'Upper A', exercises: ['Leg Press', 'Bulgarian Split Squat'] }];

describe('templateDaysFor', () => {
  it('bloku snage pokazuje redosled za snagu', () => {
    expect(templateDaysFor({ days: hypertrophy, strengthDays: strength }, Goal.Strength)).toBe(strength);
  });

  it('bloku hipertrofije pokazuje redosled iz šablona', () => {
    expect(templateDaysFor({ days: hypertrophy, strengthDays: strength }, Goal.Hypertrophy)).toBe(hypertrophy);
  });

  it('stariji odgovor bez redosleda za snagu pada na isti spisak', () => {
    expect(templateDaysFor({ days: hypertrophy }, Goal.Strength)).toBe(hypertrophy);
  });

  it('prazan šablon ne crta prazan okvir', () => {
    expect(templateDaysFor({ days: [] }, Goal.Hypertrophy)).toBeNull();
    expect(templateDaysFor(undefined, Goal.Strength)).toBeNull();
  });
});
