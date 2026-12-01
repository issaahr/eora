import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import type { ImportBatchDetail } from '../types/imports';

vi.mock('../services/api', () => ({ api: { get: vi.fn(), post: vi.fn() } }));
vi.mock('../services/sessionService', () => ({
  sessionService: {
    get: async () => ({ username: 'titular fictício', expiresAt: new Date(Date.now() + 600_000).toISOString() }),
  },
}));

const batch = {
  id: 'lote-teste',
  createdAt: '2026-10-12T15:00:00Z',
  lastAttemptAt: '2026-10-12T15:01:00Z',
  itemCount: 2,
  pendingCount: 0,
  failureCount: 1,
  reviewCount: 1,
  appliedCount: 0,
};
const detail: ImportBatchDetail = {
  batch,
  items: [
    {
      number: 1,
      description: 'Mercado fictício da nova origem',
      amountDecimal: '83.42',
      currency: 'BRL',
      date: '2026-10-12',
      forecastBillingMonth: null,
      status: 'PossibleDuplicate',
      reason: 'PossibleDuplicate',
      issues: [],
      matches: [
        {
          id: 42,
          description: 'Mercado fictício existente',
          amountDecimal: '83.42',
          date: '2026-10-12',
          billingDueDateToApply: null,
        },
      ],
    },
    {
      number: 2,
      description: 'Outro movimento fictício',
      amountDecimal: '10.00',
      currency: 'BRL',
      date: '2026-10-12',
      forecastBillingMonth: null,
      status: 'Failed',
      reason: 'ProcessingFailed',
      issues: [],
      matches: [],
    },
  ],
};

function renderImports() {
  render(
    <MemoryRouter initialEntries={['/imports']}>
      <App />
    </MemoryRouter>,
  );
}

beforeEach(() => vi.resetAllMocks());

it('mostra falha de consulta e estado vazio após uma nova tentativa', async () => {
  vi.mocked(api.get)
    .mockRejectedValueOnce(new Error())
    .mockResolvedValueOnce({ data: { page: 1, items: [], hasNext: false } });
  const user = userEvent.setup();
  renderImports();
  expect(await screen.findByRole('alert')).toHaveTextContent('Não foi possível carregar as importações.');
  await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));
  expect(await screen.findByText('Nenhuma importação registrada.')).toBeVisible();
});

it('reprocessa pelo ID do lote e solicita confirmação antes de vincular uma duplicata', async () => {
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data: url === '/api/imports' ? { page: 1, items: [batch], hasNext: false } : detail,
  }));
  const resolved: ImportBatchDetail = {
    batch: { ...batch, appliedCount: 1, reviewCount: 0 },
    items: [{ ...detail.items[0], status: 'AlreadyImported', reason: null, matches: [] }, detail.items[1]],
  };
  vi.mocked(api.post).mockResolvedValueOnce({ data: detail }).mockResolvedValueOnce({ data: resolved });
  const user = userEvent.setup();
  renderImports();
  const navigation = await screen.findByRole('navigation', { name: 'Navegação principal' });
  expect(within(navigation).getByRole('link', { name: 'Importar' })).toHaveAttribute('aria-current', 'page');
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));
  await user.click(await screen.findByRole('button', { name: 'Reprocessar lote' }));
  expect(api.post).toHaveBeenCalledWith('/api/imports/lote-teste/retry');
  await user.click(await screen.findByRole('button', { name: 'Confirmar correspondência' }));
  const dialog = await screen.findByRole('dialog', { name: 'Confirmar correspondência?' });
  expect(api.post).toHaveBeenCalledTimes(1);
  await user.click(within(dialog).getByRole('button', { name: 'Confirmar' }));
  expect(api.post).toHaveBeenLastCalledWith('/api/imports/lote-teste/items/1/resolve', {
    decision: 'MatchExisting',
    transactionId: 42,
  });
  expect(await screen.findByText(/Vinculado a um lançamento/)).toBeVisible();
});

it('abre um lote antigo na próxima página', async () => {
  const olderBatch = { ...batch, id: 'lote-antigo', createdAt: '2026-09-01T15:00:00Z' };
  vi.mocked(api.get).mockImplementation(async (url, config) => {
    if (url !== '/api/imports') return { data: { ...detail, batch: olderBatch } };
    const page = (config?.params as { page: number }).page;
    return { data: { page, items: [page === 1 ? batch : olderBatch], hasNext: page === 1 } };
  });
  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Próxima' }));
  expect(await screen.findByText('Página 2')).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'Ver lote' }));
  expect(await screen.findByText('Mercado fictício da nova origem')).toBeVisible();
  expect(api.get).toHaveBeenCalledWith(
    '/api/imports/lote-antigo',
    expect.objectContaining({ signal: expect.anything() }),
  );
  await user.click(screen.getByRole('button', { name: 'Anterior' }));
  expect(await screen.findByText('Página 1')).toBeVisible();
});
