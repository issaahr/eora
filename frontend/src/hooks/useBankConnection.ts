import { useState } from 'react';

import { readApiFailure } from '../services/apiFailure';
import { importService } from '../services/importService';
import type { BankConnectSession } from '../types/imports';

type PendingConnection = { attemptId: string; itemId?: string };

export function useBankConnection() {
  const [session, setSession] = useState<BankConnectSession>();
  const [pending, setPending] = useState<PendingConnection>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  async function start(sourceId?: string) {
    if (busy || session) return;
    setBusy(true);
    setError(undefined);
    setPending(undefined);
    try {
      setSession(await importService.startBankConnection(sourceId));
    } catch (error) {
      setError(readApiFailure(error).detail || 'Não foi possível abrir a conexão bancária. Tente novamente.');
    } finally {
      setBusy(false);
    }
  }

  async function complete(attempt: PendingConnection) {
    if (busy) return false;
    setSession(undefined);
    setBusy(true);
    setError(undefined);
    setPending(attempt);
    try {
      await importService.completeBankConnection(attempt.attemptId, attempt.itemId);
      setPending(undefined);
      return true;
    } catch (error) {
      const failure = readApiFailure(error);
      if (failure.status === 404) setPending(undefined);
      setError(failure.detail || failureMessage(failure.status));
      return false;
    } finally {
      setBusy(false);
    }
  }

  return {
    session,
    pending,
    busy,
    error,
    start,
    complete,
    dismissWidget: () => setSession(undefined),
    dismissAttempt: () => {
      setPending(undefined);
      setError(undefined);
    },
    widgetError: () => {
      setSession(undefined);
      setError('O Pluggy Connect não pôde concluir a autorização. Tente novamente.');
    },
  };
}

function failureMessage(status?: number) {
  return status === 409
    ? 'A autorização ainda não pôde ser confirmada. Confira o banco e tente novamente.'
    : 'Não foi possível concluir o vínculo bancário. Tente novamente.';
}
