/**
 * Today's date on the lifter's calendar, as YYYY-MM-DD.
 *
 * Report G10: `new Date().toISOString()` gives the UTC date, so between midnight and 1 a.m. (2 a.m. in
 * summer) in Serbia the plan wizard offered yesterday as the start. A date picker works in local days,
 * so the default has to as well.
 */
export function localIsoDate(date: Date = new Date()): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/**
 * How far from today, in either direction, a plan may start. The server holds the same rule with one day
 * of slack on each side, because its "today" is the UTC day (`PlanStartDate.ZoneToleranceDays`).
 */
export const PLAN_START_WINDOW_YEARS = 1;

/**
 * Why a plan cannot start on `value` (a YYYY-MM-DD from a date field), or null when it can.
 *
 * Report G5: an emptied date field went to the server and came back as a raw JSON error, and the year
 * 0001 was accepted. The wizard now says what is wrong before anything is sent.
 */
export function planStartProblem(value: string, today: Date = new Date()): string | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return 'Izaberi datum početka plana.';
  }

  const [year, month, day] = value.split('-').map(Number);
  const start = new Date(year, month - 1, day);
  const earliest = sameDayYearsAway(today, -PLAN_START_WINDOW_YEARS);
  const latest = sameDayYearsAway(today, PLAN_START_WINDOW_YEARS);

  return start < earliest || start > latest ? 'Plan može da počne najviše godinu dana pre ili posle današnjeg dana.' : null;
}

/**
 * The same calendar day `years` away, with the 29th of February going to the 28th as .NET's `AddYears`
 * does. `new Date(2029, 1, 29)` rolls over to the 1st of March, which the server would refuse.
 */
function sameDayYearsAway(today: Date, years: number): Date {
  const year = today.getFullYear() + years;
  const result = new Date(year, today.getMonth(), today.getDate());
  return result.getMonth() === today.getMonth() ? result : new Date(year, today.getMonth() + 1, 0);
}
