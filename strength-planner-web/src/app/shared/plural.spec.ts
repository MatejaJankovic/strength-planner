import { plural } from './plural';

describe('plural', () => {
  it('bira oblik po poslednjoj cifri, a 11-14 uvek poslednji', () => {
    const sets = (count: number) => plural(count, 'serija', 'serije', 'serija*');

    expect([1, 21, 101].map(sets)).toEqual(['serija', 'serija', 'serija']);
    expect([2, 4, 23].map(sets)).toEqual(['serije', 'serije', 'serije']);
    expect([0, 5, 11, 12, 14, 20, 111, 112].map(sets)).toEqual(Array(8).fill('serija*'));
  });

  it('kod decimalnog broja odlučuje poslednja decimala', () => {
    const sets = (count: number) => plural(count, 'serija', 'serije', 'serija*');

    expect([0.1, 11.1, 2.3, 12.4, 0.5, 2.5, 3.8].map(sets)).toEqual([
      'serija',
      'serija',
      'serije',
      'serije',
      'serija*',
      'serija*',
      'serija*',
    ]);
  });
});
