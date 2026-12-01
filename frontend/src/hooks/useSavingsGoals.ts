import { useCallback, useEffect, useState } from 'react';

import { savingsGoalConflict, savingsGoalService } from '../services/savingsGoalService';
import type { ContributionRequest, SavingsContribution, SavingsGoal, SavingsGoalRequest } from '../types/savingsGoal';

const loading = { status: 'loading' } as const;
type Result<T> = { status: 'ready'; data: T } | { status: 'error' };

function useSavingsQuery<T>(load: (signal: AbortSignal) => Promise<T>, keepData = false) {
  const [revision, setRevision] = useState(0);
  const [state, setState] = useState<{ load: typeof load; revision: number; result: Result<T> }>();

  useEffect(() => {
    const controller = new AbortController();
    const complete = (result: Result<T>) => {
      if (!controller.signal.aborted) setState({ load, revision, result });
    };
    void load(controller.signal).then(
      (data) => complete({ status: 'ready', data }),
      () => complete({ status: 'error' }),
    );
    return () => controller.abort();
  }, [load, revision]);

  return {
    result:
      state?.load === load && (state.revision === revision || (keepData && state.result.status === 'ready'))
        ? state.result
        : loading,
    retry: () => setRevision((value) => value + 1),
  };
}

export function useSavingsGoals() {
  const { result, retry } = useSavingsQuery(savingsGoalService.list, true);
  return {
    result,
    retry,
    async saveGoal(request: SavingsGoalRequest, creationKey: string, goal?: SavingsGoal) {
      try {
        await savingsGoalService.saveGoal(request, creationKey, goal);
      } catch (error) {
        if (savingsGoalConflict(error)) retry();
        throw error;
      }
      retry();
    },
  };
}

export function useSavingsContributions(goalId: number) {
  const load = useCallback((signal: AbortSignal) => savingsGoalService.listContributions(goalId, signal), [goalId]);
  const { result, retry } = useSavingsQuery(load);
  async function changeContribution(action: Promise<void>) {
    try {
      await action;
    } catch (error) {
      if (savingsGoalConflict(error)) retry();
      throw error;
    }
    retry();
  }

  return {
    result,
    retry,
    saveContribution: (id: string, request: ContributionRequest, version?: string) =>
      changeContribution(savingsGoalService.saveContribution(goalId, id, request, version)),
    cancelContribution: (contribution: SavingsContribution) =>
      changeContribution(savingsGoalService.cancelContribution(goalId, contribution.id, contribution.version)),
  };
}

export function useSavingsTransfers(page: number) {
  const load = useCallback((signal: AbortSignal) => savingsGoalService.listTransfers(page, signal), [page]);
  return useSavingsQuery(load);
}
