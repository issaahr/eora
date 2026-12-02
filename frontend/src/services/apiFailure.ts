import { isAxiosError } from 'axios';

export function readApiFailure(error: unknown) {
  if (!isAxiosError<{ detail?: unknown }>(error)) return {};

  const detail = error.response?.data?.detail;
  return {
    status: error.response?.status,
    detail: typeof detail === 'string' ? detail : undefined,
  };
}
