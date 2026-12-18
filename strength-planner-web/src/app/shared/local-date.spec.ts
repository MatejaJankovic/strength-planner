import { localIsoDate, planStartProblem } from './local-date';

describe('localIsoDate', () => {
  it('uses the local calendar day, not the UTC one', () => {
    // 00:30 on 17 December in Belgrade, where UTC is still on the 16th. A stub, so the test does not
    // depend on the zone it runs in: CI runs in UTC, where a real Date has the same day in both.
    const justAfterMidnightInBelgrade = {
      getFullYear: () => 2026,
      getMonth: () => 11,
      getDate: () => 17,
      toISOString: () => '2026-12-16T23:30:00.000Z',
    } as unknown as Date;

    expect(localIsoDate(justAfterMidnightInBelgrade)).toBe('2026-12-17');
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

  it('takes the 29th of February a year away to the 28th, as the server does', () => {
    const leapDay = new Date(2028, 1, 29);

    expect(planStartProblem('2029-02-28', leapDay)).toBeNull();
    expect(planStartProblem('2029-03-01', leapDay)).toContain('godinu dana');
    expect(planStartProblem('2027-02-28', leapDay)).toBeNull();
  });

  it('accepts today and a year either way', () => {
    expect(planStartProblem('2026-12-17', today)).toBeNull();
    expect(planStartProblem('2027-12-17', today)).toBeNull();
    expect(planStartProblem('2025-12-17', today)).toBeNull();
  });
});
