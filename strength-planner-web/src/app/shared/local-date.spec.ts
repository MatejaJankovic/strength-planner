import { localIsoDate, planStartProblem } from './local-date';

describe('localIsoDate', () => {
  it('uses the local calendar day, not the UTC one', () => {
    // 00:30 local time; in any zone east of UTC the UTC date is still the previous day.
    const justAfterMidnight = new Date(2026, 11, 17, 0, 30);

    expect(localIsoDate(justAfterMidnight)).toBe('2026-12-17');
  });

  it('pads month and day', () => {
    expect(localIsoDate(new Date(2027, 0, 5))).toBe('2027-01-05');
  });
});

describe('planStartProblem', () => {
  const today = new Date(2026, 11, 17);

  it('asks for a date when the field is empty', () => {
    expect(planStartProblem('', today)).toBe('Izaberi datum početka plana.');
  });

  it('refuses the year 0001 and anything over a year away', () => {
    expect(planStartProblem('0001-01-01', today)).toContain('godinu dana');
    expect(planStartProblem('2027-12-18', today)).toContain('godinu dana');
    expect(planStartProblem('2025-12-16', today)).toContain('godinu dana');
  });

  it('accepts today and a year either way', () => {
    expect(planStartProblem('2026-12-17', today)).toBeNull();
    expect(planStartProblem('2027-12-17', today)).toBeNull();
    expect(planStartProblem('2025-12-17', today)).toBeNull();
  });
});
