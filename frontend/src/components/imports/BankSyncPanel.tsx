import { Alert, Button, Stack, TextField, Typography } from '@mui/material';
import { lazy, Suspense, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { z } from 'zod';

import { useBankConnection } from '../../hooks/useBankConnection';
import { useBankSyncStatus } from '../../hooks/useBankSyncStatus';
import type { BankSyncStatus } from '../../types/imports';
import { ConfirmDialog } from '../common/ConfirmDialog';
import { BankReferenceMappingField } from './BankReferenceMappingField';

const PluggyConnect = lazy(async () => ({ default: (await import('react-pluggy-connect')).PluggyConnect }));
const pendingAuthorization = 'USER_AUTHORIZATION_PENDING';
const resumeKey = 'pluggyAttempt';

const labels: Record<BankSyncStatus['status'], string> = {
  AwaitingReconciliation: 'Reconexão em andamento. Conclua a conferência para retomar as leituras.',
  Disconnected: 'Banco desconectado. O histórico está disponível no Livro-caixa.',
  InactiveProfile: 'Esta origem pertence a outro perfil. Leituras suspensas.',
  IdentificationRequired: 'Leituras suspensas. Reconecte a origem que deseja manter para identificar o canal.',
  Pending: 'Aguardando a primeira leitura.',
  Ready: 'Última leitura concluída.',
  Failed: 'A leitura falhou. A próxima tentativa é automática.',
  ReauthorizationRequired: 'Autorize novamente para retomar a sincronização.',
};

const statusTones: Partial<Record<BankSyncStatus['status'], { color: string; symbol: string }>> = {
  Ready: { color: 'success.main', symbol: '✓' },
  ReauthorizationRequired: { color: 'warning.main', symbol: '!' },
  Failed: { color: 'error.main', symbol: '×' },
};

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Fortaleza',
});

const mappingSchema = z.array(
  z.object({
    currentAccount: z.uuid(),
    originalAccount: z.uuid(),
    movements: z.record(z.uuid(), z.uuid()).optional(),
    window: z.object({ outsideWindow: z.array(z.uuid()).min(1), newMovements: z.array(z.uuid()).min(1) }).optional(),
  }),
);

function readMappings(mappingText: string) {
  try {
    return mappingSchema.safeParse(JSON.parse(mappingText || '[]'));
  } catch {
    return mappingSchema.safeParse(null);
  }
}

export function BankSyncPanel({ onRead, personal = false }: { onRead?: () => void; personal?: boolean }) {
  const { result, refresh } = useBankSyncStatus(onRead);
  const connection = useBankConnection();
  const [params, setParams] = useSearchParams();
  const [disconnecting, setDisconnecting] = useState<BankSyncStatus>();
  const [connected, setConnected] = useState(false);
  const [linkForm, setLinkForm] = useState<{ sourceId?: string }>();
  const [itemId, setItemId] = useState('');
  const [code, setCode] = useState('');
  const [mappingText, setMappingText] = useState('');
  const [renewing, setRenewing] = useState(false);
  const mapping = useMemo(() => readMappings(mappingText), [mappingText]);
  const mappings = mappingText.trim() && mapping.success ? mapping.data : undefined;
  const mappingField = (
    <BankReferenceMappingField value={mappingText} valid={mapping.success} onChange={setMappingText} />
  );
  const validCode = !code || /^\d{3}$/.test(code);
  function start(sourceId?: string) {
    setConnected(false);
    setCode('');
    setMappingText('');
    setRenewing(Boolean(sourceId));
    if (personal) {
      setItemId('');
      setLinkForm({ sourceId });
    } else void connection.start(sourceId);
  }
  const resumed = z.uuid().safeParse(params.get(resumeKey));
  const pending = connection.pending ?? (resumed.success ? { attemptId: resumed.data, itemId: undefined } : undefined);
  const disabled = connection.busy || Boolean(connection.session);

  function clearReturn() {
    if (!params.has(resumeKey)) return;
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        next.delete(resumeKey);
        return next;
      },
      { replace: true },
    );
  }

  async function complete(attemptId: string, itemId?: string) {
    if (!mapping.success) return;
    const outcome = await connection.complete({ attemptId, itemId }, code || undefined, mappings);
    if (outcome === 'expired' || outcome === 'completed') clearReturn();
    if (outcome === 'completed') {
      setConnected(true);
      refresh();
    }
  }

  const session = connection.session;
  return (
    <Stack component="div" spacing={2}>
      {connection.error && !disconnecting && <Alert severity="error">{connection.error}</Alert>}
      {disconnecting && (
        <ConfirmDialog
          open
          title={`Desconectar ${disconnecting.bankName ?? 'banco'}?`}
          message="O Eora vai parar as leituras e preservar seu histórico. Para revogar o consentimento na instituição, use o canal do banco."
          confirmLabel="Desconectar"
          error={connection.error}
          isConfirming={connection.busy}
          onCancel={() => {
            setDisconnecting(undefined);
            connection.dismissAttempt();
          }}
          onConfirm={async () => {
            if (await connection.disconnect(disconnecting.sourceId)) {
              setConnected(false);
              setDisconnecting(undefined);
              refresh();
            }
          }}
        />
      )}
      {connected && <Alert severity="success">Vínculo concluído. A leitura será feita automaticamente.</Alert>}
      {session && (
        <Suspense fallback={<Typography role="status">Abrindo conexão bancária…</Typography>}>
          <PluggyConnect
            connectToken={session.token}
            updateItem={session.itemId ?? undefined}
            connectorIds={session.connectorIds.length ? session.connectorIds : undefined}
            includeSandbox={session.sandbox}
            products={['ACCOUNTS', 'CREDIT_CARDS', 'TRANSACTIONS']}
            onSuccess={({ item }) => complete(session.attemptId, item.id)}
            onClose={connection.dismissWidget}
            onError={({ data }) => {
              const item = data?.item;
              if (
                item &&
                (item.executionStatus === pendingAuthorization || item.error?.code === pendingAuthorization)
              ) {
                connection.awaitBank(session.attemptId, item.id);
                setParams(
                  (current) => {
                    const next = new URLSearchParams(current);
                    next.set(resumeKey, session.attemptId);
                    return next;
                  },
                  { replace: true },
                );
              } else connection.widgetError();
            }}
            onLoadError={connection.widgetError}
          />
        </Suspense>
      )}
      {personal && linkForm ? (
        <Stack
          component="form"
          spacing={2}
          onSubmit={async (event) => {
            event.preventDefault();
            if (!z.uuid().safeParse(itemId).success || !validCode) return;
            if (await connection.linkPersonal({ ...linkForm, itemId, institutionCode: code || undefined, mappings })) {
              setConnected(true);
              setLinkForm(undefined);
              refresh();
            }
          }}
        >
          <Typography>
            Autorize ou renove o banco no Meu Pluggy. No Dashboard da aplicação, copie o ID do item compartilhado.
          </Typography>
          <TextField
            label="ID do item no Dashboard"
            value={itemId}
            onChange={(event) => setItemId(event.target.value.trim())}
          />
          <TextField
            label="Código COMPE da instituição, se solicitado"
            value={code}
            onChange={(event) => setCode(event.target.value.trim())}
          />
          {linkForm.sourceId && mappingField}
          <Button
            type="submit"
            disabled={disabled || !mapping.success || !validCode || !z.uuid().safeParse(itemId).success}
          >
            Vincular item autorizado
          </Button>
          <Button disabled={disabled} onClick={() => setLinkForm(undefined)}>
            Cancelar
          </Button>
        </Stack>
      ) : pending ? (
        <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap' }}>
          {connection.pending?.awaitingBank && (
            <Alert severity="info">Confirme a autorização no banco e volte para concluir a conexão.</Alert>
          )}
          {(renewing || (resumed.success && !connection.pending?.awaitingBank)) && mappingField}
          <TextField
            label="Código COMPE, se solicitado"
            value={code}
            onChange={(event) => setCode(event.target.value.trim())}
          />
          <Button
            variant="outlined"
            disabled={disabled}
            onClick={() => void complete(pending.attemptId, pending.itemId)}
          >
            Concluir conexão
          </Button>
          <Button
            disabled={disabled}
            onClick={() => {
              clearReturn();
              connection.dismissAttempt();
            }}
          >
            Dispensar
          </Button>
        </Stack>
      ) : null}
      {result.status === 'loading' && <Typography role="status">Consultando sincronização…</Typography>}
      {result.status === 'error' && <Alert severity="error">Não foi possível consultar a sincronização.</Alert>}
      {result.status === 'ready' &&
        (result.data.length === 0 ? (
          <Typography>Nenhum banco conectado.</Typography>
        ) : (
          <Stack component="ul" spacing={2} sx={{ m: 0, pl: 0 }}>
            {result.data.map((bank) => (
              <Stack component="li" key={bank.sourceId} sx={{ borderBottom: 1, borderColor: 'divider', pb: 1 }}>
                <Stack
                  direction="row"
                  sx={{ alignItems: 'baseline', justifyContent: 'space-between', flexWrap: 'wrap', gap: 1 }}
                >
                  <Typography>
                    {bank.bankName ?? 'Conexão bancária'}
                    {bank.sandbox ? ' · Sandbox' : ''}
                  </Typography>
                  <Typography
                    variant="body2"
                    sx={{
                      border: 1,
                      px: 2,
                      color: statusTones[bank.status]?.color ?? 'text.secondary',
                    }}
                  >
                    <span aria-hidden="true">{statusTones[bank.status]?.symbol} </span>
                    {bank.status === 'Pending' && bank.lastSuccessAt
                      ? 'Aguardando uma nova leitura.'
                      : (labels[bank.status] ?? 'Estado da conexão indisponível.')}
                  </Typography>
                </Stack>
                {bank.institutionDeclared != null && (
                  <Typography variant="body2" color="text.secondary">
                    {bank.institutionDeclared
                      ? 'Instituição informada pelo titular.'
                      : 'Instituição identificada pelo provedor.'}
                  </Typography>
                )}
                <Stack direction="row" sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 1 }}>
                  {bank.lastSuccessAt && (
                    <Typography variant="body2" color="text.secondary" sx={{ mr: 'auto' }}>
                      Última leitura em {dateTime.format(new Date(bank.lastSuccessAt))}
                    </Typography>
                  )}
                  <Button
                    size="small"
                    disabled={
                      disabled ||
                      Boolean(pending) ||
                      !bank.canReconnect ||
                      !Object.prototype.hasOwnProperty.call(labels, bank.status)
                    }
                    sx={{ alignSelf: 'flex-start' }}
                    onClick={() => {
                      start(bank.sourceId);
                    }}
                  >
                    Reconectar {bank.bankName ?? 'banco'}
                  </Button>
                  {bank.canReconnect &&
                    bank.status !== 'Disconnected' &&
                    bank.status !== 'IdentificationRequired' &&
                    bank.status !== 'InactiveProfile' &&
                    Object.prototype.hasOwnProperty.call(labels, bank.status) && (
                      <Button
                        size="small"
                        disabled={disabled || Boolean(pending)}
                        sx={{ alignSelf: 'flex-start' }}
                        onClick={() => {
                          connection.dismissAttempt();
                          setDisconnecting(bank);
                        }}
                      >
                        Desconectar {bank.bankName ?? 'banco'}
                      </Button>
                    )}
                </Stack>
              </Stack>
            ))}
          </Stack>
        ))}
      <Stack direction="row" sx={{ flexWrap: 'wrap', gap: 2 }}>
        {!pending && !linkForm && (
          <Button
            variant="outlined"
            disabled={disabled}
            sx={{ alignSelf: 'flex-start' }}
            onClick={() => {
              start();
            }}
          >
            {result.status === 'ready' && result.data.length > 0 ? 'Conectar outro banco' : 'Conectar banco'}
          </Button>
        )}
        <Button onClick={refresh} disabled={result.status === 'loading'} sx={{ alignSelf: 'flex-start' }}>
          Atualizar estado
        </Button>
      </Stack>
    </Stack>
  );
}
