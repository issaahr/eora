import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeAll, beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import { sessionExpiredEvent } from '../services/sessionEvents';
import { sessionService } from '../services/sessionService';
import type { MonthlySummary } from '../types/monthlySummary';
import { todayInFortaleza } from '../utils/calendar';

vi.mock('../services/api', () => ({ api: { get: vi.fn() } }));
vi.mock('../services/sessionService', () => ({
  sessionService: { get: vi.fn(), login: vi.fn(), logout: vi.fn() },
}));

beforeAll(async () => {
  // Prepare as telas do fluxo de acesso antes de medir suas interações.
  await Promise.all([import('./SignInPage'), import('./SummaryPage'), import('./HistoryPage'), import('./DemoRoutes')]);
});

beforeEach(() => {
  vi.resetAllMocks();
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/category-limits/usage') return { data: { items: [] } };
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
    if (url === '/api/transaction/history/insights') {
      const data = {
        month: `${todayInFortaleza().slice(0, 7)}-01`,
        incomeDecimal: '0.00',
        expenseDecimal: '0.00',
        netMovementDecimal: '0.00',
        uncategorizedExpenseDecimal: '0.00',
        categories: [],
        comparison: null,
      } satisfies MonthlySummary;
      return { data };
    }
    return { data: [] };
  });
});

it('pede login e retoma a rota interna com o filtro do Livro-caixa', async () => {
  vi.mocked(sessionService.get).mockResolvedValue(null);
  vi.mocked(sessionService.login).mockResolvedValue({
    username: 'usuário fictício',
    expiresAt: new Date(Date.now() + 600_000).toISOString(),
  });
  const user = userEvent.setup();
  render(
    <MemoryRouter initialEntries={['/history?month=2026-11']}>
      <App />
    </MemoryRouter>,
  );

  expect(await screen.findByRole('heading', { name: 'Veja a Eora funcionando' })).toBeVisible();
  expect(api.get).not.toHaveBeenCalled();
  const typedPassword = crypto.randomUUID();
  await user.click(await screen.findByRole('button', { name: 'Entrar com minha conta' }));
  await user.type(screen.getByLabelText('Usuário'), 'usuário fictício');
  await user.type(screen.getByLabelText('Senha'), typedPassword);
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
  expect(screen.getByRole('button', { name: 'Escolher mês e ano' })).toHaveTextContent('nov');
  expect(sessionService.login).toHaveBeenCalledOnce();
  const submittedRequest = vi.mocked(sessionService.login).mock.calls[0][0];
  expect(submittedRequest.username).toBe('usuário fictício');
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

  await user.click(await screen.findByRole('button', { name: 'Entrar com minha conta' }));
  await user.type(await screen.findByLabelText('Usuário'), 'usuário fictício');
  await user.type(screen.getByLabelText('Senha'), crypto.randomUUID());
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByRole('alert')).toHaveTextContent('Usuário ou senha inválidos.');
  expect(api.get).not.toHaveBeenCalled();
});

it('oculta o Livro-caixa quando o prazo da sessão termina sem uma nova requisição', async () => {
  vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] });
  try {
    vi.mocked(sessionService.get).mockResolvedValue({
      username: 'usuário fictício',
      expiresAt: new Date(Date.now() + 30 * 86_400_000).toISOString(),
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
      vi.advanceTimersByTime(25 * 86_400_000);
    });
    expect(screen.getByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
    act(() => {
      vi.advanceTimersByTime(5 * 86_400_000);
    });
    expect(screen.getByRole('heading', { name: 'Veja a Eora funcionando' })).toBeVisible();
  } finally {
    vi.useRealTimers();
  }
});

it.each(['logout', 'sessão expirada'])('oculta o Livro-caixa após %s', async (mode) => {
  vi.mocked(sessionService.get).mockResolvedValue({
    username: 'usuário fictício',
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
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Sair' }));
    expect(sessionService.logout).toHaveBeenCalledOnce();
  } else {
    act(() => {
      window.dispatchEvent(new Event(sessionExpiredEvent));
    });
  }

  await waitFor(() => expect(screen.getByRole('heading', { name: 'Veja a Eora funcionando' })).toBeVisible());
  expect(screen.queryByRole('heading', { name: 'Livro-caixa' })).not.toBeInTheDocument();
});

it.each([
  ['retomar o foco', () => window.dispatchEvent(new Event('focus'))],
  ['voltar à aba', () => document.dispatchEvent(new Event('visibilitychange'))],
  ['restaurar a página', () => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }))],
] as const)('oculta o Livro-caixa se a sessão for revogada ao %s', async (_label, resume) => {
  vi.mocked(sessionService.get)
    .mockResolvedValueOnce({ username: 'usuário fictício', expiresAt: new Date(Date.now() + 600_000).toISOString() })
    .mockResolvedValueOnce(null);
  render(
    <MemoryRouter initialEntries={['/history']}>
      <App />
    </MemoryRouter>,
  );

  expect(await screen.findByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
  act(() => {
    resume();
  });

  expect(await screen.findByRole('heading', { name: 'Veja a Eora funcionando' })).toBeVisible();
  expect(screen.queryByRole('heading', { name: 'Livro-caixa' })).not.toBeInTheDocument();
  expect(sessionService.get).toHaveBeenCalledTimes(2);
});

it('abre o Resumo ao trocar de usuário depois de sair do Livro-caixa', async () => {
  const expiresAt = new Date(Date.now() + 600_000).toISOString();
  vi.mocked(sessionService.get).mockResolvedValue({ username: 'ana', expiresAt });
  vi.mocked(sessionService.login).mockResolvedValue({ username: 'bruno', expiresAt });
  vi.mocked(sessionService.logout).mockResolvedValue(undefined);
  const user = userEvent.setup();
  render(
    <MemoryRouter initialEntries={['/history?accountId=123']}>
      <App />
    </MemoryRouter>,
  );

  expect(await screen.findByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'Sair' }));
  await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Sair' }));
  await user.click(await screen.findByRole('button', { name: 'Entrar com minha conta' }));
  await user.type(await screen.findByLabelText('Usuário'), 'bruno');
  await user.type(screen.getByLabelText('Senha'), crypto.randomUUID());
  await user.click(screen.getByRole('button', { name: 'Entrar' }));

  expect(await screen.findByRole('region', { name: 'Totais do mês' })).toHaveTextContent('0,00');
  expect(screen.getByRole('heading', { name: /Balanço de/ })).toBeVisible();
  expect(screen.queryByRole('heading', { name: 'Livro-caixa' })).not.toBeInTheDocument();
});

it('abre a demonstração sem autenticar e atualiza o resumo com a importação fictícia', async () => {
  vi.mocked(sessionService.get).mockResolvedValue(null);
  const user = userEvent.setup();
  render(
    <MemoryRouter>
      <App />
    </MemoryRouter>,
  );
  await screen.findByRole('heading', { name: 'Veja a Eora funcionando' });
  await user.click(await screen.findByRole('link', { name: 'Experimentar a demonstração' }));
  const before = await screen.findByRole('region', { name: 'Totais do mês' });
  expect(before).toHaveTextContent(/3\.713,50/);
  await user.click(screen.getByRole('link', { name: 'Importar' }));
  await user.click(screen.getByRole('button', { name: 'Simular importação' }));
  await user.click(screen.getByRole('link', { name: 'Ver resumo do mês' }));
  expect(await screen.findByRole('region', { name: 'Totais do mês' })).toHaveTextContent(/3\.624,50/);
  expect(sessionService.login).not.toHaveBeenCalled();
  expect(api.get).not.toHaveBeenCalled();
});

it.each(['pendente', 'indisponível'])('abre a demo com a API de sessão %s', async (state) => {
  if (state === 'pendente') vi.mocked(sessionService.get).mockReturnValue(new Promise(() => {}));
  else vi.mocked(sessionService.get).mockRejectedValue(new Error('offline'));
  const user = userEvent.setup();
  render(
    <MemoryRouter>
      <App />
    </MemoryRouter>,
  );
  if (state === 'indisponível') await screen.findByRole('alert');
  await user.click(await screen.findByRole('link', { name: 'Experimentar a demonstração' }));
  await user.click(screen.getByRole('link', { name: 'Importar' }));
  await user.click(screen.getByRole('button', { name: 'Simular importação' }));
  await user.click(screen.getByRole('link', { name: 'Ver resumo do mês' }));
  expect(await screen.findByRole('region', { name: 'Totais do mês' })).toHaveTextContent(/3\.624,50/);
});

it('mostra apenas o login ao abrir uma rota de demonstração no privado', async () => {
  vi.stubEnv('VITE_PRIVATE_ENTRY', 'true');
  try {
    vi.mocked(sessionService.get).mockResolvedValue(null);
    render(
      <MemoryRouter initialEntries={['/demo/summary']}>
        <App />
      </MemoryRouter>,
    );
    expect(await screen.findByRole('heading', { name: 'Entrar com a sua conta' })).toBeVisible();
    expect(screen.queryByText(/demonstração/i)).not.toBeInTheDocument();
  } finally {
    vi.unstubAllEnvs();
  }
});
