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

/** How far from today, in either direction, a plan may start; the server holds the same rule. */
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
  const earliest = new Date(today.getFullYear() - PLAN_START_WINDOW_YEARS, today.getMonth(), today.getDate());
  const latest = new Date(today.getFullYear() + PLAN_START_WINDOW_YEARS, today.getMonth(), today.getDate());

  return start < earliest || start > latest ? 'Plan može da počne najviše godinu dana pre ili posle današnjeg dana.' : null;
}
