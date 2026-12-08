import { isCalendarMonth, todayInFortaleza } from './calendar';

export function reportingMonth(search: URLSearchParams) {
  const month = search.get('mes');
  if (isCalendarMonth(month)) return month;
  const legacy = search.get('month');
  return isCalendarMonth(legacy) ? legacy : todayInFortaleza().slice(0, 7);
}

export function withReportingMonth(search: URLSearchParams, month: string) {
  const next = new URLSearchParams(search);
  next.delete('month');
  next.set('mes', month);
  return next;
}

export function monthlyLink(pathname: string, month: string) {
  return { pathname, search: '?' + new URLSearchParams({ mes: month }) };
}
