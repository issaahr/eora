import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import { sessionExpiredEvent } from '../services/sessionEvents';
import { sessionService } from '../services/sessionService';

vi.mock('../services/api', () => ({ api: { get: vi.fn() } }));
vi.mock('../services/sessionService', () => ({
  sessionService: { get: vi.fn(), login: vi.fn(), logout: vi.fn() },
}));

beforeEach(() => {
  vi.resetAllMocks();
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/transaction/history/paged') {
      return {
        data: {
          items: [],
          totalCount: 0,
          page: 1,
          pageSize: 20,
          incomeDecimal: '0.00',
          expenseDecimal: '0.00',
          netMovementDecimal: '0.00',
        },
      };
    }
    return { data: [] };
  });
});

it('pede login e retoma a rota interna com o filtro do Livro-caixa', async () => {
  vi.mocked(sessionService.get).mockResolvedValue(null);
  vi.mocked(sessionService.login).mockResolvedValue({
    username: 'titular fictício',
    expiresAt: new Date(Date.now() + 600_000).toISOString(),
  });
  const user = userEvent.setup();
  render(
    <MemoryRouter initialEntries={['/history?month=2026-11']}>
      <App />
    </MemoryRouter>,
  );

  expect(await screen.findByRole('heading', { name: 'Entrar no Eora' })).toBeVisible();
  expect(api.get).not.toHaveBeenCalled();
  const typedPassword = crypto.randomUUID();
  await user.type(screen.getByLabelText('Usuário'), 'titular fictício');
  await user.type(screen.getByLabelText('Senha'), typedPassword);
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
  expect(screen.getByLabelText('Mês')).toHaveValue('2026-11');
  expect(sessionService.login).toHaveBeenCalledOnce();
  const submittedRequest = vi.mocked(sessionService.login).mock.calls[0][0];
  expect(submittedRequest.username).toBe('titular fictício');
  expect(submittedRequest.password).toBe(typedPassword);
});

it('exibe erro genérico em login inválido e mantém o formulário de entrada', async () => {
  vi.mocked(sessionService.get).mockResolvedValue(null);
  vi.mocked(sessionService.login).mockRejectedValue({ isAxiosError: true, response: { status: 401 } });
  const user = userEvent.setup();
  render(
    <MemoryRouter>
      <App />
    </MemoryRouter>,
  );

  await user.type(await screen.findByLabelText('Usuário'), 'titular fictício');
  await user.type(screen.getByLabelText('Senha'), crypto.randomUUID());
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('Usuário ou senha inválidos.');
  expect(api.get).not.toHaveBeenCalled();
});

it('oculta o Livro-caixa quando o prazo da sessão termina sem uma nova requisição', async () => {
  vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] });
  try {
    vi.mocked(sessionService.get).mockResolvedValue({
      username: 'titular fictício',
      expiresAt: new Date(Date.now() + 1000).toISOString(),
    });
    await act(async () => {
      render(
        <MemoryRouter initialEntries={['/history']}>
          <App />
        </MemoryRouter>,
      );
    });

    expect(screen.getByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
    act(() => {
      vi.advanceTimersByTime(1000);
    });
    expect(screen.getByRole('heading', { name: 'Entrar no Eora' })).toBeVisible();
  } finally {
    vi.useRealTimers();
  }
});

it.each(['logout', 'sessão expirada'])('oculta o Livro-caixa após %s', async (mode) => {
  vi.mocked(sessionService.get).mockResolvedValue({
    username: 'titular fictício',
    expiresAt: new Date(Date.now() + 600_000).toISOString(),
  });
  vi.mocked(sessionService.logout).mockResolvedValue(undefined);
  const user = userEvent.setup();
  render(
    <MemoryRouter initialEntries={['/history']}>
      <App />
    </MemoryRouter>,
  );

  expect(await screen.findByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
  if (mode === 'logout') {
    await user.click(screen.getByRole('button', { name: 'Sair' }));
    expect(sessionService.logout).toHaveBeenCalledOnce();
  } else {
    act(() => {
      window.dispatchEvent(new Event(sessionExpiredEvent));
    });
  }

  await waitFor(() => expect(screen.getByRole('heading', { name: 'Entrar no Eora' })).toBeVisible());
  expect(screen.queryByRole('heading', { name: 'Livro-caixa' })).not.toBeInTheDocument();
});
