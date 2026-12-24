import { setsLabel } from './sets-label';

describe('setsLabel', () => {
  it('oblik prati broj koji se vidi', () => {
    expect([1, 3, 12, 21].map(setsLabel)).toEqual(['1 serija', '3 serije', '12 serija', '21 serija']);
    expect([0.5, 2.5, 12.3].map(setsLabel)).toEqual(['0,5 serija', '2,5 serija', '12,3 serije']);
    // 2,96 se piše kao 3, pa i imenica prati trojku.
    expect(setsLabel(2.96)).toBe('3 serije');
  });
});
