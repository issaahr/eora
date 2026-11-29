import axios from 'axios';

import { sessionExpiredEvent } from './sessionEvents';

/**
 * Instância única do axios, com a base URL vindo de variável de ambiente.
 * Evita repetição de URL base em cada chamada e centraliza configuração futura.
 */
export const api = axios.create({
  baseURL: import.meta.env.VITE_API_URL,
  withCredentials: true,
  headers: {
    'Content-Type': 'application/json',
  },
});

api.interceptors.request.use(async (request) => {
  if (request.method && !['get', 'head', 'options'].includes(request.method.toLowerCase())) {
    const { data } = await api.get<{ token: string }>('/api/session/csrf', { signal: request.signal });
    request.headers.set('X-CSRF-Token', data.token);
  }
  return request;
});

api.interceptors.response.use(undefined, (error: unknown) => {
  if (
    axios.isAxiosError(error) &&
    error.response?.status === 401 &&
    error.config?.url !== '/api/session/login' &&
    error.config?.url !== '/api/session'
  ) {
    window.dispatchEvent(new Event(sessionExpiredEvent));
  }
  return Promise.reject(error);
});
