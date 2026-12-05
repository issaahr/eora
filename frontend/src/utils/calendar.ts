export function todayInFortaleza() {
  const parts = new Intl.DateTimeFormat('pt-BR', {
    timeZone: 'America/Fortaleza',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts();
  const year = parts.find(({ type }) => type === 'year')?.value;
  const month = parts.find(({ type }) => type === 'month')?.value;
  const day = parts.find(({ type }) => type === 'day')?.value;

  return `${year}-${month}-${day}`;
}

export function isCalendarMonth(value: string | null): value is string {
  return value !== null && /^(?!0000)\d{4}-(0[1-9]|1[0-2])$/.test(value);
}

const monthNames = new Intl.DateTimeFormat('pt-BR', { month: 'long', timeZone: 'UTC' });
const monthWithYear = new Intl.DateTimeFormat('pt-BR', { month: 'long', year: 'numeric', timeZone: 'UTC' });

export function monthLabel(month: string, includeYear = true) {
  const date = new Date(`${month.slice(0, 7)}-01T00:00:00Z`);
  return (includeYear ? monthWithYear : monthNames).format(date);
}

export function offsetMonth(month: string, offset: number) {
  const [year, monthOfYear] = month.split('-').map(Number);
  const index = year * 12 + monthOfYear - 1 + offset;
  if (index < 12 || index >= 120000) return null;
  return `${String(Math.floor(index / 12)).padStart(4, '0')}-${String((index % 12) + 1).padStart(2, '0')}`;
}
