import { useState } from 'react';

import { readApiFailure } from '../services/apiFailure';
import { importService } from '../services/importService';
import type { BankAccountAlias, BankConnectSession, PersonalBankLink } from '../types/imports';

type PendingConnection = { attemptId: string; itemId?: string; awaitingBank?: boolean };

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

  async function complete(attempt: PendingConnection, institutionCode?: string, mappings?: BankAccountAlias[]) {
    if (busy) return;
    setSession(undefined);
    setBusy(true);
    setError(undefined);
    setPending(attempt);
    try {
      await importService.completeBankConnection(attempt.attemptId, attempt.itemId, institutionCode, mappings);
      setPending(undefined);
      return 'completed';
    } catch (error) {
      const failure = readApiFailure(error);
      if (failure.status === 404) setPending(undefined);
      setError(failure.detail || failureMessage(failure.status));
      return failure.status === 404 ? 'expired' : 'retry';
    } finally {
      setBusy(false);
    }
  }

  return {
    async disconnect(sourceId: string) {
      if (busy) return false;
      setBusy(true);
      setError(undefined);
      try {
        await importService.disconnectBank(sourceId);
        return true;
      } catch (error) {
        setError(readApiFailure(error).detail || 'Não foi possível desconectar o banco. Tente novamente.');
        return false;
      } finally {
        setBusy(false);
      }
    },
    async linkPersonal(request: PersonalBankLink) {
      if (busy) return false;
      setBusy(true);
      setError(undefined);
      try {
        await importService.linkPersonal(request);
        return true;
      } catch (error) {
        setError(readApiFailure(error).detail || 'Confira a autorização no Meu Pluggy e o ID do item.');
        return false;
      } finally {
        setBusy(false);
      }
    },
    session,
    pending,
    busy,
    error,
    start,
    complete,
    awaitBank(attemptId: string, itemId: string) {
      setSession(undefined);
      setError(undefined);
      setPending({ attemptId, itemId, awaitingBank: true });
    },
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
