import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeAll, beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import { sessionService } from '../services/sessionService';
import type { ImportBatchDetail } from '../types/imports';

vi.mock('../services/api', () => ({ api: { get: vi.fn(), post: vi.fn(), postForm: vi.fn() } }));
vi.mock('../services/sessionService', () => ({
  sessionService: {
    get: async () => ({ username: 'titular fictício', expiresAt: new Date(Date.now() + 600_000).toISOString() }),
  },
}));

beforeAll(async () => {
  // A compilação do módulo pelo Vitest pertence à preparação, fora das esperas da interface.
  await import('./ImportsPage');
});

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
      canConfirmBillingDate: false,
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
      canConfirmBillingDate: false,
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

it('confirma o vencimento de uma cobrança pendente no mesmo lote', async () => {
  const charge = {
    ...detail.items[0],
    status: 'NeedsReview' as const,
    canConfirmBillingDate: true,
    reason: null,
    issues: [{ field: 'Card', code: 'UnknownBillingMonth' }],
    matches: [],
  };
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data: url === '/api/imports' ? { page: 1, items: [batch], hasNext: false } : { batch, items: [charge] },
  }));
  vi.mocked(api.post).mockResolvedValue({
    data: { batch, items: [{ ...charge, status: 'Imported', canConfirmBillingDate: false, issues: [] }] },
  });
  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));
  expect(await screen.findByText('Informe o vencimento confirmado da fatura que contém esta cobrança.')).toBeVisible();
  const date = await screen.findByLabelText('Vencimento da fatura');
  fireEvent.change(date, { target: { value: '2026-10-01' } });
  await user.click(screen.getByRole('button', { name: 'Confirmar vencimento' }));
  expect(screen.getByText(/Informe um vencimento igual/)).toBeVisible();
  expect(api.post).not.toHaveBeenCalled();
  fireEvent.change(date, { target: { value: '2026-11-10' } });
  await user.click(screen.getByRole('button', { name: 'Confirmar vencimento' }));
  expect(api.post).toHaveBeenCalledWith('/api/imports/lote-teste/items/1/billing-date', {
    billingDueDate: '2026-11-10',
  });
  expect(await screen.findByText('Nenhuma pendência neste lote.')).toBeVisible();
  expect(screen.getByRole('heading', { name: 'Resultado do lote' })).toHaveFocus();
  expect(await screen.findByText('Importado')).toBeVisible();
});

beforeEach(() => vi.resetAllMocks());

it('apresenta códigos desconhecidos sem oferecer decisões não suportadas', async () => {
  const item = {
    ...detail.items[0],
    status: 'toString',
    reason: null,
    date: '0001-01-01',
    issues: [{ field: 'Operation', code: 'FutureIssue' }],
    reviewedOperation: 'constructor',
    operationChoices: ['FutureOperation', 'constructor'],
    matches: [],
  };
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data: url === '/api/imports' ? { page: 1, items: [batch], hasNext: false } : { batch, items: [item] },
  }));
  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));

  expect(await screen.findByText('Estado indisponível')).toBeVisible();
  expect(screen.getByText('Confira os dados do movimento na origem.')).toBeVisible();
  expect(screen.getByText('Decisão registrada · Natureza revisada')).toBeVisible();
  expect(screen.getByText(/Data indisponível/)).toBeVisible();
  expect(screen.queryByRole('button', { name: 'FutureOperation' })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: 'constructor' })).not.toBeInTheDocument();
  expect(api.post).not.toHaveBeenCalled();
});

it('mantém a importação de planilha disponível quando falta configuração bancária', async () => {
  const session = vi.spyOn(sessionService, 'get').mockResolvedValue({
    username: 'titular fictício',
    expiresAt: new Date(Date.now() + 600_000).toISOString(),
    bankConfigurationUnavailable: true,
  });
  try {
    vi.mocked(api.get).mockResolvedValue({ data: { page: 1, items: [], hasNext: false } });
    renderImports();
    expect(await screen.findByText(/Conexão bancária indisponível/)).toBeVisible();
    expect(screen.getByLabelText('Arquivo CSV ou XLSX')).toBeEnabled();
    expect(screen.queryByRole('button', { name: 'Conectar banco' })).toBeNull();
  } finally {
    session.mockRestore();
  }
});

it('associa pelo mês uma compra pendente sem exigir dia de vencimento', async () => {
  const item = {
    ...detail.items[0],
    status: 'NeedsReview',
    reason: null,
    matches: [],
    billingMonthReview: { month: null, purchaseDate: '2026-10-12', version: null },
  };
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data: url === '/api/imports' ? { page: 1, items: [batch], hasNext: false } : { batch, items: [item] },
  }));
  vi.mocked(api.post).mockResolvedValue({
    data: {
      batch,
      items: [{ ...item, status: 'Imported', billingMonthReview: { ...item.billingMonthReview, month: '2026-11-01' } }],
    },
  });
  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));
  await user.click(await screen.findByRole('button', { name: 'Associar mês da fatura' }));
  expect(screen.getByLabelText('Mês da fatura')).toHaveFocus();
  await user.click(screen.getByRole('button', { name: 'Cancelar' }));
  expect(screen.getByRole('button', { name: 'Associar mês da fatura' })).toHaveFocus();
  await user.keyboard('{Enter}');
  fireEvent.change(screen.getByLabelText('Mês da fatura'), { target: { value: '2026-11' } });
  screen.getByRole('button', { name: 'Salvar mês' }).focus();
  await user.keyboard('{Enter}');
  expect(await screen.findByText('Nenhuma pendência neste lote.')).toBeVisible();
  expect(screen.getByRole('heading', { name: 'Resultado do lote' })).toHaveFocus();
  expect(api.post).toHaveBeenCalledWith('/api/imports/lote-teste/items/1/billing-month', {
    month: '2026-11-01',
    version: null,
  });
  expect(await screen.findByText(/Mês da fatura ·/)).toBeVisible();
});

it('mostra as compras de uma previsão comum antes de confirmar o mês em lote', async () => {
  const estimated = {
    ...detail.items[0],
    status: 'Provisional',
    reason: null,
    matches: [],
    forecastBillingMonth: '2026-11-01',
    billingMonthReview: { month: '2026-11-01', purchaseDate: '2026-10-12', version: 1 },
  };
  const items = [
    { ...estimated, description: 'Compra fictícia A' },
    { ...estimated, number: 2, description: 'Compra fictícia B' },
  ];
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data: url === '/api/imports' ? { page: 1, items: [batch], hasNext: false } : { batch, items },
  }));
  vi.mocked(api.post).mockResolvedValue({ data: { batch, items: [] } });
  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));
  await user.click(await screen.findByRole('button', { name: /Confirmar 2 compras/ }));
  const dialog = within(await screen.findByRole('dialog'));
  expect(dialog.getByText(/Compra fictícia A.*Compra fictícia B/)).toBeVisible();
  expect(api.post).not.toHaveBeenCalled();
  await user.tab();
  expect(dialog.getByRole('button', { name: 'Confirmar mês' })).toHaveFocus();
  await user.keyboard('{Enter}');
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(screen.getByRole('heading', { name: 'Resultado do lote' })).toHaveFocus();
  expect(api.post).toHaveBeenCalledWith('/api/imports/lote-teste/billing-month', {
    month: '2026-11-01',
    items: [
      { number: 1, version: 1 },
      { number: 2, version: 1 },
    ],
  });
});

it('mostra mensagem de revisão para códigos conhecidos e desconhecidos sem oferecer confirmação indevida', async () => {
  const pending = {
    ...detail.items[0],
    status: 'NeedsReview',
    canConfirmBillingDate: true,
    reason: null,
    matches: [],
  };
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data:
      url === '/api/imports'
        ? { page: 1, items: [batch], hasNext: false }
        : {
            batch,
            items: [
              { ...pending, operationChoices: ['Purchase'], issues: [{ field: 'Card', code: 'MissingCardDetails' }] },
              { ...pending, number: 2, issues: [{ field: 'Card', code: 'FutureIssue' }] },
              { ...pending, number: 3, reason: '__proto__', issues: [] },
            ],
          },
  }));

  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));

  expect(await screen.findByText(/A origem não identificou a natureza/)).toBeVisible();
  expect(screen.getByRole('button', { name: 'Compra no cartão' })).toBeVisible();
  expect(screen.getAllByText('Confira os dados do movimento na origem.')).toHaveLength(2);
  expect(screen.queryByRole('button', { name: 'Confirmar vencimento' })).not.toBeInTheDocument();
});

it('mostra falha de consulta e estado vazio após uma nova tentativa', async () => {
  vi.mocked(api.get)
    .mockRejectedValueOnce(new Error())
    .mockResolvedValueOnce({ data: { page: 1, items: [], hasNext: false } });
  const user = userEvent.setup();
  renderImports();
  expect(await screen.findByRole('alert')).toHaveTextContent('Não foi possível carregar as importações.');
  await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));
  expect(screen.getByRole('heading', { name: /^Lotes recentes/ })).toHaveFocus();
  expect(await screen.findByText('Nenhuma importação registrada.')).toBeVisible();
});

it('carrega a próxima página de correspondências do mesmo item', async () => {
  const first = detail.items[0];
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data:
      url === '/api/imports'
        ? { page: 1, items: [batch], hasNext: false }
        : url.endsWith('/matches')
          ? { matches: [{ ...first.matches[0], id: 52, description: 'Outra compra fictícia' }], hasNext: false }
          : { batch, items: [{ ...first, hasMoreMatches: true }] },
  }));
  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));
  await user.click(await screen.findByRole('button', { name: 'Carregar mais correspondências' }));
  expect(await screen.findByText(/Outra compra fictícia/)).toBeVisible();
  expect(api.get).toHaveBeenCalledWith('/api/imports/lote-teste/items/1/matches', { params: { afterId: 42 } });
  expect(screen.getAllByRole('button', { name: 'Confirmar correspondência' })).toHaveLength(2);
  expect(screen.queryByRole('button', { name: 'Carregar mais correspondências' })).toBeNull();
});

it('reprocessa pelo ID do lote e solicita confirmação antes de vincular uma duplicata', async () => {
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data: url === '/api/imports' ? { page: 1, items: [batch], hasNext: false } : detail,
  }));
  const resolved: ImportBatchDetail = {
    batch: { ...batch, appliedCount: 1, reviewCount: 0 },
    items: [{ ...detail.items[0], status: 'AlreadyImported', reason: null, matches: [] }, detail.items[1]],
  };
  vi.mocked(api.post)
    .mockResolvedValueOnce({ data: { ...detail, refresh: { reobserved: 18, missingItems: [19] } } })
    .mockResolvedValueOnce({ data: resolved });
  const user = userEvent.setup();
  renderImports();
  const navigation = await screen.findByRole('navigation', { name: 'Navegação principal' });
  expect(within(navigation).getByRole('link', { name: 'Importar' })).toHaveAttribute('aria-current', 'page');
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));
  await user.click(await screen.findByRole('button', { name: 'Reprocessar lote' }));
  expect(api.post).toHaveBeenCalledWith('/api/imports/lote-teste/retry');
  expect(await screen.findByText(/Movimentos reobservados: 18/)).toHaveTextContent(
    'Ausentes: 1. Itens preservados: 19.',
  );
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

it('devolve o foco após confirmar pelo teclado e atualiza as contagens de um lote unitário', async () => {
  const pending = { ...batch, itemCount: 1, failureCount: 0 };
  const applied = { ...pending, appliedCount: 1, reviewCount: 0 };
  let current = pending;
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data:
      url === '/api/imports'
        ? { page: 1, items: [current], hasNext: false }
        : { batch: pending, items: [detail.items[0]] },
  }));
  vi.mocked(api.post).mockImplementation(async () => {
    current = applied;
    return { data: { batch: applied, items: [{ ...detail.items[0], status: 'AlreadyImported', matches: [] }] } };
  });
  const user = userEvent.setup();
  renderImports();
  await user.click(await screen.findByRole('button', { name: 'Ver lote' }));
  const trigger = await screen.findByRole('button', { name: 'Confirmar correspondência' });
  trigger.focus();
  await user.keyboard('{Enter}');
  const dialog = await screen.findByRole('dialog');
  expect(within(dialog).getByRole('button', { name: 'Cancelar' })).toHaveFocus();
  await user.tab();
  await user.keyboard('{Enter}');
  await waitFor(() => expect(dialog).not.toBeInTheDocument());
  expect(screen.getByRole('heading', { name: 'Resultado do lote' })).toHaveFocus();
  expect(screen.getByText(/1 movimento · 1 aplicado$/)).toBeVisible();
  await user.click(screen.getByRole('button', { name: /Voltar para Importar/ }));
  expect(await screen.findByText('1 aplicado de 1')).toBeVisible();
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
  expect(screen.getByRole('heading', { name: 'Lotes recentes' })).toHaveFocus();
  await user.click(screen.getByRole('button', { name: 'Ver lote' }));
  expect(await screen.findByText('Mercado fictício da nova origem')).toBeVisible();
  expect(api.get).toHaveBeenCalledWith(
    '/api/imports/lote-antigo',
    expect.objectContaining({ signal: expect.anything() }),
  );
  await user.click(screen.getByRole('button', { name: /Voltar para Importar/ }));
  expect(screen.getByRole('button', { name: 'Ver lote' })).toHaveFocus();
  await user.click(screen.getByRole('button', { name: 'Anterior' }));
  expect(await screen.findByText('Página 1')).toBeVisible();
  expect(screen.getByRole('heading', { name: 'Lotes recentes' })).toHaveFocus();
});

it('escolhe a aba, valida a prévia e envia a confirmação antes de abrir o resultado', async () => {
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data:
      url === '/api/account'
        ? [{ id: 7, name: 'Conta fictícia' }]
        : url === '/api/imports'
          ? { page: 1, items: [batch], hasNext: false }
          : detail,
  }));
  const structure = { sheets: ['Instruções', 'Movimentos'], hasAccountColumn: false, accountLabels: [] };
  vi.mocked(api.postForm)
    .mockResolvedValueOnce({ data: { ...structure, sheet: null, rowCount: 0 } })
    .mockResolvedValueOnce({ data: { ...structure, sheet: 'Movimentos', rowCount: 2 } })
    .mockResolvedValueOnce({
      data: {
        acceptedCount: 1,
        previewToken: 'previa-ficticia',
        rows: [
          {
            number: 2,
            cells: { descricao: 'Mercado fictício', data: '05/10/2026' },
            errors: {},
            amountDecimal: '83.42',
            accountName: 'Conta fictícia',
          },
          {
            number: 3,
            cells: { data: '31/11/2026' },
            errors: { data: 'Informe uma data válida.' },
            amountDecimal: null,
          },
        ],
      },
    })
    .mockResolvedValueOnce({ data: detail });
  const user = userEvent.setup();
  renderImports();

  await screen.findByRole('heading', { name: 'Importar planilha' });
  const file = new File(['fictício'], 'modelo.xlsx');
  await user.upload(screen.getByLabelText('Arquivo CSV ou XLSX'), file);
  await user.click(screen.getByRole('button', { name: 'Ler arquivo' }));
  await user.selectOptions(await screen.findByLabelText('Aba do Excel'), 'Movimentos');
  await user.selectOptions(await screen.findByLabelText('Conta de destino'), '7');
  await user.selectOptions(screen.getByLabelText('Tipo da conta'), 'BankAccount');
  await user.click(screen.getByRole('button', { name: 'Gerar prévia' }));

  expect(await screen.findByText('Linha 3 · Data — Informe uma data válida.')).toBeVisible();
  expect(screen.getByText(/83,42/)).toBeVisible();
  expect(api.postForm).toHaveBeenCalledTimes(3);
  await user.click(screen.getByRole('button', { name: 'Confirmar 1 linha' }));

  const [url, payload] = vi.mocked(api.postForm).mock.calls[3];
  const form = payload as FormData;
  expect(url).toBe('/api/imports/spreadsheet/confirm');
  expect(form.get('file')).toBe(file);
  expect(form.get('sheet')).toBe('Movimentos');
  expect(form.get('previewToken')).toBe('previa-ficticia');
  expect(JSON.parse(form.get('mapping') as string)).toEqual({
    mode: 'SingleAccount',
    accounts: [{ accountId: 7, kind: 'BankAccount' }],
  });
  expect(await screen.findByRole('heading', { name: 'Resultado do lote' })).toBeVisible();
  expect(await screen.findByRole('button', { name: 'Confirmar correspondência' })).toBeVisible();
});
