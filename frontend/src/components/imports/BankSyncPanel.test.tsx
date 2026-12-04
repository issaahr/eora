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
  PluggyConnect: (props: {
    onSuccess: (data: { item: { id: string } }) => void;
    onError: (data: { data: { item: { id: string; executionStatus: string } } }) => void;
    onClose: () => void;
  }) => {
    widget.opened(props);
    return (
      <div role="dialog" aria-label="Pluggy Connect">
        <button onClick={() => props.onSuccess({ item: { id: widget.item } })}>Autorizar no banco</button>
        <button
          onClick={() =>
            props.onError({ data: { item: { id: widget.item, executionStatus: 'USER_AUTHORIZATION_PENDING' } } })
          }
        >
          Aguardar autorização
        </button>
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
    canReconnect: status !== 'InactiveProfile',
    sourceId: crypto.randomUUID(),
    bankName,
    status,
    sandbox: true,
    lastSuccessAt: null,
    nextAttemptAt: new Date().toISOString(),
  };
}

beforeEach(() => vi.resetAllMocks());

it('abre o catálogo regular configurado na Pluggy quando a API devolve a lista vazia', async () => {
  vi.mocked(api.get).mockResolvedValue({ data: [] });
  vi.mocked(api.post).mockResolvedValue({ data: { ...session(), sandbox: false, connectorIds: [] } });
  render(
    <MemoryRouter>
      <BankSyncPanel />
    </MemoryRouter>,
  );
  await userEvent.click(await screen.findByRole('button', { name: 'Conectar banco' }));
  await screen.findByRole('dialog');
  expect(widget.opened).toHaveBeenLastCalledWith(
    expect.objectContaining({ connectorIds: undefined, includeSandbox: false }),
  );
});

it('vincula um novo banco e direciona a reconexão para o banco selecionado', async () => {
  const user = userEvent.setup();
  const first = bank('Banco fictício A', 'ReauthorizationRequired');
  const second = bank('Banco fictício B');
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
  await screen.findByRole('button', { name: 'Reconectar Banco fictício B' });
  expect(screen.getByText('Vínculo concluído. A leitura será feita automaticamente.')).toBeInTheDocument();

  await user.click(screen.getByRole('button', { name: 'Reconectar Banco fictício A' }));
  const renewal = await screen.findByRole('dialog', { name: 'Pluggy Connect' });
  expect(api.post).toHaveBeenNthCalledWith(3, path, { sourceId: first.sourceId });
  expect(widget.opened).toHaveBeenLastCalledWith(expect.objectContaining({ updateItem: reconnectSession.itemId }));
  expect(widget.opened.mock.lastCall?.[0].forceAskForCredentials).toBeFalsy();
  widget.item = reconnectSession.itemId!;
  await user.click(within(renewal).getByRole('button', { name: 'Autorizar no banco' }));
  expect(api.post).toHaveBeenNthCalledWith(4, `${path}/${reconnectSession.attemptId}/complete`, {
    itemId: widget.item,
  });
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(screen.getByRole('button', { name: 'Reconectar Banco fictício B' })).toBeInTheDocument();
});

it('envia os movimentos preservados e novos na revisão da janela pessoal', async () => {
  const user = userEvent.setup();
  const source = bank('Banco fictício', 'AwaitingReconciliation');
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
  await user.click(await screen.findByRole('button', { name: 'Reconectar Banco fictício' }));
  await user.type(screen.getByLabelText('ID do item no Dashboard'), itemId);
  await user.click(screen.getByText('Conferir IDs que mudaram na origem'));
  await user.click(screen.getByLabelText('Correspondências confirmadas em JSON'));
  await user.paste(JSON.stringify(mappings));
  await user.click(screen.getByRole('button', { name: 'Vincular item autorizado' }));
  expect(api.post).toHaveBeenCalledWith(
    '/api/pluggy/personal',
    expect.objectContaining({ itemId, sourceId: source.sourceId, mappings }),
  );
});

it('retoma a conexão no retorno OAuth sem depender de um item na URL', async () => {
  const user = userEvent.setup();
  const attemptId = crypto.randomUUID();
  vi.mocked(api.get).mockResolvedValue({ data: [] });
  vi.mocked(api.post).mockResolvedValue({ data: { sourceId: crypto.randomUUID() } });
  render(
    <MemoryRouter initialEntries={[`/imports?pluggyAttempt=${attemptId}`]}>
      <BankSyncPanel />
    </MemoryRouter>,
  );

  await user.click(await screen.findByRole('button', { name: 'Concluir conexão' }));
  expect(api.post).toHaveBeenCalledWith(`${path}/${attemptId}/complete`, {});
  await screen.findByRole('button', { name: 'Conectar banco' });
  expect(screen.queryByRole('button', { name: 'Concluir conexão' })).not.toBeInTheDocument();
});

it('pede a atualização dos lotes quando há uma leitura nova', async () => {
  const user = userEvent.setup();
  const onRead = vi.fn();
  const pending = bank('Banco fictício', 'Pending');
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
  await screen.findByText('Última leitura concluída.');
  expect(onRead).toHaveBeenCalledTimes(1);
  await user.click(screen.getByRole('button', { name: 'Atualizar estado' }));
  await screen.findByText('Última leitura concluída.');
  expect(onRead).toHaveBeenCalledTimes(1);
});

it('exibe uma mensagem genérica quando a API envia um estado desconhecido', async () => {
  vi.mocked(api.get).mockResolvedValue({ data: [{ ...bank('Banco fictício'), status: 'FuturoEstado' }] });
  render(
    <MemoryRouter>
      <BankSyncPanel />
    </MemoryRouter>,
  );
  expect(await screen.findByText('Estado da conexão indisponível.')).toBeInTheDocument();
});

it('mantém a tentativa pendente até o banco confirmar', async () => {
  const attempt = session();
  widget.item = crypto.randomUUID();
  vi.mocked(api.get).mockResolvedValue({ data: [] });
  vi.mocked(api.post)
    .mockResolvedValueOnce({ data: attempt })
    .mockResolvedValueOnce({ data: { sourceId: crypto.randomUUID() } });
  render(
    <MemoryRouter>
      <BankSyncPanel />
    </MemoryRouter>,
  );
  await userEvent.click(await screen.findByRole('button', { name: 'Conectar banco' }));
  await userEvent.click(await screen.findByRole('button', { name: 'Aguardar autorização' }));
  expect(await screen.findByText('Confirme a autorização no banco e volte para concluir a conexão.')).toBeVisible();
  expect(api.post).toHaveBeenCalledTimes(1);
  await userEvent.click(screen.getByRole('button', { name: 'Concluir conexão' }));
  expect(api.post).toHaveBeenLastCalledWith(path + '/' + attempt.attemptId + '/complete', { itemId: widget.item });
  expect(await screen.findByText('Vínculo concluído. A leitura será feita automaticamente.')).toBeVisible();
});

it('libera uma nova conexão quando a tentativa de retorno expirou', async () => {
  vi.mocked(api.get).mockResolvedValue({ data: [] });
  vi.mocked(api.post).mockRejectedValue({ isAxiosError: true, response: { status: 404 } });
  render(
    <MemoryRouter initialEntries={['/imports?pluggyAttempt=' + crypto.randomUUID()]}>
      <BankSyncPanel />
    </MemoryRouter>,
  );
  await userEvent.click(await screen.findByRole('button', { name: 'Concluir conexão' }));
  expect(await screen.findByRole('button', { name: 'Conectar banco' })).toBeVisible();
  expect(screen.queryByRole('button', { name: 'Concluir conexão' })).not.toBeInTheDocument();
});

it('confirma a interrupção local e mantém a reconexão disponível', async () => {
  const user = userEvent.setup();
  const source = bank('Banco fictício');
  vi.mocked(api.get)
    .mockResolvedValueOnce({ data: [source] })
    .mockResolvedValue({ data: [{ ...source, status: 'Disconnected' }] });
  vi.mocked(api.post).mockResolvedValue({});
  render(
    <MemoryRouter>
      <BankSyncPanel />
    </MemoryRouter>,
  );
  await user.click(await screen.findByRole('button', { name: 'Desconectar Banco fictício' }));
  await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Cancelar' }));
  expect(api.post).not.toHaveBeenCalled();
  await user.click(screen.getByRole('button', { name: 'Desconectar Banco fictício' }));
  await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Desconectar' }));
  expect(api.post).toHaveBeenCalledWith('/api/pluggy/connections/' + source.sourceId + '/disconnect');
  expect(await screen.findByText('Banco desconectado. O histórico está disponível no Livro-caixa.')).toBeVisible();
  expect(screen.getByRole('button', { name: 'Reconectar Banco fictício' })).toBeEnabled();
});
