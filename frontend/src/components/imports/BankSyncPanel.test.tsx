import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, expect, it, vi } from 'vitest';

import { api } from '../../services/api';
import type { BankConnectSession, BankSyncStatus } from '../../types/imports';
import { BankSyncPanel } from './BankSyncPanel';

const widget = vi.hoisted(() => ({ opened: vi.fn(), item: '' }));
vi.mock('../../services/api', () => ({ api: { get: vi.fn(), post: vi.fn() } }));
vi.mock('react-pluggy-connect', () => ({
  PluggyConnect: (props: { onSuccess: (data: { item: { id: string } }) => void; onClose: () => void }) => {
    widget.opened(props);
    return (
      <div role="dialog" aria-label="Pluggy Connect">
        <button onClick={() => props.onSuccess({ item: { id: widget.item } })}>Autorizar no banco</button>
        <button onClick={props.onClose}>Fechar widget</button>
      </div>
    );
  },
}));

const path = '/api/pluggy/connect/attempts';

function session(itemId: string | null = null): BankConnectSession {
  return {
    attemptId: crypto.randomUUID(),
    token: crypto.randomUUID(),
    itemId,
    connectorIds: [42],
    sandbox: true,
    expiresAt: new Date(Date.now() + 30 * 60_000).toISOString(),
  };
}

function bank(bankName: string, status: BankSyncStatus['status'] = 'Ready'): BankSyncStatus {
  return {
    canReconnect: status !== "InactiveProfile",
    sourceId: crypto.randomUUID(),
    bankName,
    status,
    sandbox: true,
    lastSuccessAt: null,
    nextAttemptAt: new Date().toISOString(),
  };
}

beforeEach(() => vi.resetAllMocks());

it('vincula um novo banco e direciona a reconexÃ£o para o banco selecionado', async () => {
  const user = userEvent.setup();
  const first = bank('Banco fictÃ­cio A', 'ReauthorizationRequired');
  const second = bank('Banco fictÃ­cio B');
  const newSession = session();
  const reconnectSession = session(crypto.randomUUID());
  widget.item = crypto.randomUUID();
  vi.mocked(api.get)
    .mockResolvedValueOnce({ data: [first] })
    .mockResolvedValue({ data: [first, second] });
  vi.mocked(api.post)
    .mockResolvedValueOnce({ data: newSession })
    .mockResolvedValueOnce({ data: { sourceId: second.sourceId } })
    .mockResolvedValueOnce({ data: reconnectSession });

  render(
    <MemoryRouter>
      <BankSyncPanel />
    </MemoryRouter>,
  );
  await user.click(await screen.findByRole('button', { name: 'Conectar outro banco' }));
  const modal = await screen.findByRole('dialog', { name: 'Pluggy Connect' });
  expect(api.post).toHaveBeenNthCalledWith(1, path, {});
  expect(widget.opened).toHaveBeenLastCalledWith(
    expect.objectContaining({
      connectToken: newSession.token,
      includeSandbox: true,
      connectorIds: newSession.connectorIds,
      updateItem: undefined,
    }),
  );
  await user.click(within(modal).getByRole('button', { name: 'Autorizar no banco' }));
  expect(api.post).toHaveBeenNthCalledWith(2, `${path}/${newSession.attemptId}/complete`, { itemId: widget.item });
  await screen.findByRole('button', { name: 'Reconectar Banco fictÃ­cio B' });
  expect(screen.getByText('VÃ­nculo concluÃ­do. A leitura serÃ¡ feita automaticamente.')).toBeInTheDocument();

  await user.click(screen.getByRole('button', { name: 'Reconectar Banco fictÃ­cio A' }));
  const renewal = await screen.findByRole('dialog', { name: 'Pluggy Connect' });
  expect(api.post).toHaveBeenNthCalledWith(3, path, { sourceId: first.sourceId });
  expect(widget.opened).toHaveBeenLastCalledWith(
    expect.objectContaining({ updateItem: reconnectSession.itemId, forceAskForCredentials: true }),
  );
  widget.item = reconnectSession.itemId!;
  await user.click(within(renewal).getByRole('button', { name: 'Autorizar no banco' }));
  expect(api.post).toHaveBeenNthCalledWith(4, `${path}/${reconnectSession.attemptId}/complete`, {
    itemId: widget.item,
  });
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(screen.getByRole('button', { name: 'Reconectar Banco fictÃ­cio B' })).toBeInTheDocument();
});

it('envia os movimentos preservados e novos na revisÃ£o da janela pessoal', async () => {
  const user = userEvent.setup();
  const source = bank('Banco fictÃ­cio', 'AwaitingReconciliation');
  vi.mocked(api.get).mockResolvedValue({ data: [source] });
  vi.mocked(api.post).mockResolvedValue({ data: { sourceId: source.sourceId } });
  const account = crypto.randomUUID();
  const itemId = crypto.randomUUID();
  const mappings = [
    {
      currentAccount: account,
      originalAccount: account,
      window: { outsideWindow: [crypto.randomUUID()], newMovements: [crypto.randomUUID()] },
    },
  ];
  render(
    <MemoryRouter>
      <BankSyncPanel personal />
    </MemoryRouter>,
  );
  await user.click(await screen.findByRole('button', { name: 'Reconectar Banco fictÃ­cio' }));
  await user.type(screen.getByLabelText('ID do item no Dashboard'), itemId);
  await user.click(screen.getByText('Conferir IDs que mudaram na origem'));
  await user.click(screen.getByLabelText('CorrespondÃªncias confirmadas em JSON'));
  await user.paste(JSON.stringify(mappings));
  await user.click(screen.getByRole('button', { name: 'Vincular item autorizado' }));
  expect(api.post).toHaveBeenCalledWith(
    '/api/pluggy/personal',
    expect.objectContaining({ itemId, sourceId: source.sourceId, mappings }),
  );
});

it('retoma a conexÃ£o no retorno OAuth sem depender de um item na URL', async () => {
  const user = userEvent.setup();
  const attemptId = crypto.randomUUID();
  vi.mocked(api.get).mockResolvedValue({ data: [] });
  vi.mocked(api.post).mockResolvedValue({ data: { sourceId: crypto.randomUUID() } });
  render(
    <MemoryRouter initialEntries={[`/imports?pluggyAttempt=${attemptId}`]}>
      <BankSyncPanel />
    </MemoryRouter>,
  );

  await user.click(await screen.findByRole('button', { name: 'Concluir conexÃ£o' }));
  expect(api.post).toHaveBeenCalledWith(`${path}/${attemptId}/complete`, {});
  await screen.findByRole('button', { name: 'Conectar banco' });
  expect(screen.queryByRole('button', { name: 'Concluir conexÃ£o' })).not.toBeInTheDocument();
});

it('pede a atualizaÃ§Ã£o dos lotes quando hÃ¡ uma leitura nova', async () => {
  const user = userEvent.setup();
  const onRead = vi.fn();
  const pending = bank('Banco fictÃ­cio', 'Pending');
  vi.mocked(api.get)
    .mockResolvedValueOnce({ data: [pending] })
    .mockResolvedValue({ data: [{ ...pending, status: 'Ready', lastSuccessAt: new Date().toISOString() }] });
  render(
    <MemoryRouter>
      <BankSyncPanel onRead={onRead} />
    </MemoryRouter>,
  );

  await screen.findByText('Aguardando a primeira leitura.');
  expect(onRead).not.toHaveBeenCalled();
  await user.click(screen.getByRole('button', { name: 'Atualizar estado' }));
  await screen.findByText('Ãšltima leitura concluÃ­da.');
  expect(onRead).toHaveBeenCalledTimes(1);
  await user.click(screen.getByRole('button', { name: 'Atualizar estado' }));
  await screen.findByText('Ãšltima leitura concluÃ­da.');
  expect(onRead).toHaveBeenCalledTimes(1);
});

it('exibe uma mensagem genÃ©rica quando a API envia um estado desconhecido', async () => {
  vi.mocked(api.get).mockResolvedValue({ data: [{ ...bank('Banco fictÃ­cio'), status: 'FuturoEstado' }] });
  render(
    <MemoryRouter>
      <BankSyncPanel />
    </MemoryRouter>,
  );
  expect(await screen.findByText('Estado da conexÃ£o indisponÃ­vel.')).toBeInTheDocument();
});
