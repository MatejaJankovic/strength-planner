import { calendarDay, dayLabel } from './day-label';

describe('dayLabel', () => {
  it('piše skraćen dan, dan i mesec', () => {
    expect(dayLabel(new Date(2026, 11, 16))).toBe('sre, 16. 12.');
    expect(dayLabel(new Date(2027, 0, 3))).toBe('ned, 3. 1.');
  });
});

describe('calendarDay', () => {
  it('ne pomera dan bez sata u drugu vremensku zonu', () => {
    const day = calendarDay('2026-12-16T00:00:00Z');

    expect([day.getFullYear(), day.getMonth(), day.getDate(), day.getHours()]).toEqual([2026, 11, 16, 0]);
  });
});
