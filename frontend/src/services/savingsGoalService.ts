import { isAxiosError } from 'axios';

import type {
  ContributionRequest,
  SavingsContribution,
  SavingsGoal,
  SavingsGoalRequest,
  SavingsTransferPage,
} from '../types/savingsGoal';
import { api } from './api';

const path = '/api/savings-goals';

export function savingsGoalConflict(error: unknown) {
  return isAxiosError(error) && error.response?.status === 409;
}

function versionHeader(version: string) {
  return { headers: { 'X-Savings-Goal-Version': version } };
}

export const savingsGoalService = {
  async list(signal: AbortSignal) {
    const { data } = await api.get<SavingsGoal[]>(path, { signal });
    return data;
  },

  async saveGoal(request: SavingsGoalRequest, creationKey: string, goal?: SavingsGoal) {
    if (goal) {
      await api.put(`${path}/${goal.id}`, request, versionHeader(goal.version));
    } else {
      await api.post(path, request, { headers: { 'Idempotency-Key': creationKey } });
    }
  },

  async listContributions(goalId: number, signal: AbortSignal) {
    const { data } = await api.get<SavingsContribution[]>(`${path}/${goalId}/contributions`, { signal });
    return data;
  },

  async saveContribution(goalId: number, id: string, request: ContributionRequest, version?: string) {
    const url = `${path}/${goalId}/contributions/${id}`;
    await api.put(url, request, version === undefined ? undefined : versionHeader(version));
  },

  async cancelContribution(goalId: number, id: string, version: string) {
    await api.put(`${path}/${goalId}/contributions/${id}/cancellation`, undefined, versionHeader(version));
  },

  async listTransfers(page: number, signal: AbortSignal) {
    const { data } = await api.get<SavingsTransferPage>(`${path}/available-transfers`, {
      params: { page },
      signal,
    });
    return data;
  },
};
