import type { MonthlySummary } from '../types/monthlySummary';
import { api } from './api';

export async function getMonthlySummary(month: string, signal: AbortSignal): Promise<MonthlySummary> {
  const { data } = await api.get<MonthlySummary>('/api/transaction/history/insights', {
    params: { month: `${month}-01` },
    signal,
  });
  return data;
}
