import { isAxiosError } from 'axios';

import type { LoginRequest, UserSession } from '../types/session';
import { api } from './api';

export const sessionService = {
  async get(signal: AbortSignal): Promise<UserSession | null> {
    try {
      const { data } = await api.get<UserSession>('/api/session', { signal });
      return data;
    } catch (error) {
      if (isAxiosError(error) && error.response?.status === 401) return null;
      throw error;
    }
  },

  async login(request: LoginRequest): Promise<UserSession> {
    const { data } = await api.post<UserSession>('/api/session/login', request);
    return data;
  },

  async logout(): Promise<void> {
    await api.post('/api/session/logout');
  },
};
