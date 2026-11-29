import { useEffect, useState } from 'react';

import { sessionExpiredEvent } from '../services/sessionEvents';
import { sessionService } from '../services/sessionService';
import type { LoginRequest, OwnerSession } from '../types/session';

export type OwnerSessionResult =
  { status: 'loading' | 'anonymous' | 'error' } | { status: 'ready'; owner: OwnerSession };

export function useOwnerSession() {
  const [result, setResult] = useState<OwnerSessionResult>({ status: 'loading' });
  const [revision, setRevision] = useState(0);

  useEffect(() => {
    const controller = new AbortController();

    void sessionService.get(controller.signal).then(
      (owner) => {
        if (!controller.signal.aborted) setResult(owner ? { status: 'ready', owner } : { status: 'anonymous' });
      },
      () => {
        if (!controller.signal.aborted) setResult({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [revision]);

  useEffect(() => {
    const expire = () => setResult({ status: 'anonymous' });
    window.addEventListener(sessionExpiredEvent, expire);
    return () => window.removeEventListener(sessionExpiredEvent, expire);
  }, []);

  return {
    result,
    retry() {
      setResult({ status: 'loading' });
      setRevision((value) => value + 1);
    },
    async login(request: LoginRequest) {
      const owner = await sessionService.login(request);
      setResult({ status: 'ready', owner });
    },
    async logout() {
      await sessionService.logout();
      setResult({ status: 'anonymous' });
    },
  };
}
