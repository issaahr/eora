import { isAxiosError } from 'axios';

import type { LoginRequest, OwnerSession } from '../types/session';
import { api } from './api';

export const sessionService = {
  async get(signal: AbortSignal): Promise<OwnerSession | null> {
    try {
      const { data } = await api.get<OwnerSession>('/api/session', { signal });
      return data;
    } catch (error) {
      if (isAxiosError(error) && error.response?.status === 401) return null;
      throw error;
    }
  },

  async login(request: LoginRequest): Promise<OwnerSession> {
    const { data } = await api.post<OwnerSession>('/api/session/login', request);
    return data;
  },

  async logout(): Promise<void> {
    await api.post('/api/session/logout');
  },
};
