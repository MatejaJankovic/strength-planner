import { calendarDateLabel, calendarDay, dayLabel, shortDate } from './day-label';

describe('dayLabel', () => {
  it('piše skraćen dan, dan i mesec', () => {
    expect(dayLabel(new Date(2026, 11, 16))).toBe('sre, 16. 12.');
    expect(dayLabel(new Date(2027, 0, 3))).toBe('ned, 3. 1.');
  });
});

describe('shortDate', () => {
  it('godinu piše samo kad se traži, sa tačkom iza nje', () => {
    expect(shortDate(new Date(2026, 11, 6))).toBe('6. 12.');
    expect(shortDate(new Date(2026, 11, 6), true)).toBe('6. 12. 2026.');
  });
});

describe('calendarDateLabel', () => {
  it('početak plana je dan u kalendaru, i zapadno od Griniča', () => {
    expect(calendarDateLabel('2026-01-05T00:00:00Z')).toBe('5. 1. 2026.');
  });
});

describe('calendarDay', () => {
  it('ne pomera dan bez sata u drugu vremensku zonu', () => {
    // Sat je namerno tu: pročitan kao trenutak pada na drugi sat ili dan u svakoj zoni, pa test važi i na CI-ju (UTC).
    const day = calendarDay('2026-12-16T18:45:00Z');

    expect([day.getFullYear(), day.getMonth(), day.getDate(), day.getHours()]).toEqual([2026, 11, 16, 0]);
  });
});
