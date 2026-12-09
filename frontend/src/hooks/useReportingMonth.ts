import { useSearchParams } from 'react-router-dom';

import { reportingMonth, withReportingMonth } from '../utils/reportingMonth';

export function useReportingMonth() {
  const [search, setSearch] = useSearchParams();
  const month = reportingMonth(search);

  function setMonth(value: string) {
    if (value !== month) setSearch(withReportingMonth(search, value));
  }

  return { month, setMonth };
}
