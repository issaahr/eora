import { useEffect, useRef, useState } from 'react';

import { sessionExpiredEvent } from '../services/sessionEvents';
import { sessionService } from '../services/sessionService';
import type { LoginRequest, UserSession } from '../types/session';

export type UserSessionResult =
  | { status: 'loading' | 'error' }
  | { status: 'anonymous'; signedOut?: boolean }
  | { status: 'ready'; user: UserSession };

export function useUserSession() {
  const [result, setResult] = useState<UserSessionResult>({ status: 'loading' });
  const [revision, setRevision] = useState(0);
  const channel = useRef<BroadcastChannel | null>(null);

  useEffect(() => {
    if (typeof BroadcastChannel === 'undefined') return;
    const sessionChannel = new BroadcastChannel('eora:session-changed');
    channel.current = sessionChannel;
    sessionChannel.onmessage = () => {
      setResult({ status: 'loading' });
      setRevision((value) => value + 1);
    };
    return () => {
      channel.current = null;
      sessionChannel.close();
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();

    void sessionService.get(controller.signal).then(
      (user) => {
        if (!controller.signal.aborted) setResult(user ? { status: 'ready', user } : { status: 'anonymous' });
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

  useEffect(() => {
    if (result.status !== 'ready') return;
    const expiresAt = Date.parse(result.user.expiresAt);
    let pendingVerification: AbortController | null = null;
    const expire = () => {
      pendingVerification?.abort();
      setResult((current) => (current === result ? { status: 'anonymous' } : current));
    };
    let timeout: number;
    const scheduleExpiration = () => {
      const remaining = expiresAt - Date.now();
      if (remaining <= 0) expire();
      else timeout = window.setTimeout(scheduleExpiration, Math.min(remaining, 2_147_483_647));
    };
    scheduleExpiration();
    const verifySession = () => {
      if (Date.now() >= expiresAt) {
        expire();
        return;
      }
      if (pendingVerification) return;

      const controller = new AbortController();
      pendingVerification = controller;
      void sessionService
        .get(controller.signal)
        .then((user) => {
          if (controller.signal.aborted) return;
          if (!user) {
            expire();
          } else if (user.username !== result.user.username || user.expiresAt !== result.user.expiresAt) {
            setResult((current) => (current === result ? { status: 'ready', user } : current));
          }
        })
        .catch(() => {
          if (!controller.signal.aborted) {
            setResult((current) => (current === result ? { status: 'error' } : current));
          }
        })
        .finally(() => {
          pendingVerification = null;
        });
    };
    const onVisibilityChange = () => {
      if (document.visibilityState === 'visible') verifySession();
    };
    const onPageShow = (event: PageTransitionEvent) => {
      if (event.persisted) verifySession();
    };
    window.addEventListener('focus', verifySession);
    document.addEventListener('visibilitychange', onVisibilityChange);
    window.addEventListener('pageshow', onPageShow);
    return () => {
      pendingVerification?.abort();
      window.clearTimeout(timeout);
      window.removeEventListener('focus', verifySession);
      document.removeEventListener('visibilitychange', onVisibilityChange);
      window.removeEventListener('pageshow', onPageShow);
    };
  }, [result]);

  return {
    result,
    retry() {
      setResult({ status: 'loading' });
      setRevision((value) => value + 1);
    },
    async login(request: LoginRequest) {
      const user = await sessionService.login(request);
      setResult({ status: 'ready', user });
      channel.current?.postMessage('changed');
    },
    async logout() {
      await sessionService.logout();
      setResult({ status: 'anonymous', signedOut: true });
      channel.current?.postMessage('changed');
    },
  };
}
