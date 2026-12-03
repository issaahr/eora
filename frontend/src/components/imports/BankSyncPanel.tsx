import { Alert, Button, Stack, Typography } from '@mui/material';
import { lazy, Suspense, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { z } from 'zod';

import { useBankConnection } from '../../hooks/useBankConnection';
import { useBankSyncStatus } from '../../hooks/useBankSyncStatus';
import type { BankSyncStatus } from '../../types/imports';

const PluggyConnect = lazy(async () => ({ default: (await import('react-pluggy-connect')).PluggyConnect }));
const resumeKey = 'pluggyAttempt';

const labels: Record<BankSyncStatus['status'], string> = {
  InactiveProfile: 'Esta origem pertence a outro perfil. Leituras suspensas.',
  IdentificationRequired: 'Leituras suspensas. Reconecte a origem que deseja manter para identificar o canal.',
  Pending: 'Aguardando a primeira leitura.',
  Ready: 'Última leitura concluída.',
  Failed: 'A leitura falhou. A próxima tentativa é automática.',
  ReauthorizationRequired: 'Autorize novamente para retomar a sincronização.',
};

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Fortaleza',
});

export function BankSyncPanel({ onRead }: { onRead?: () => void }) {
  const { result, refresh } = useBankSyncStatus(onRead);
  const connection = useBankConnection();
  const [params, setParams] = useSearchParams();
  const [connected, setConnected] = useState(false);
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
    if (await connection.complete({ attemptId, itemId })) {
      clearReturn();
      setConnected(true);
      refresh();
    }
  }

  const session = connection.session;
  return (
    <Stack component="section" aria-labelledby="bank-sync-title" spacing={2}>
      <Typography id="bank-sync-title" component="h2" variant="h3">
        Conexões bancárias
      </Typography>
      {connection.error && <Alert severity="error">{connection.error}</Alert>}
      {connected && <Alert severity="success">Vínculo concluído. A leitura será feita automaticamente.</Alert>}
      {session && (
        <Suspense fallback={<Typography role="status">Abrindo conexão bancária…</Typography>}>
          <PluggyConnect
            connectToken={session.token}
            updateItem={session.itemId ?? undefined}
            connectorIds={session.connectorIds}
            includeSandbox={session.sandbox}
            products={['ACCOUNTS', 'CREDIT_CARDS', 'TRANSACTIONS']}
            forceAskForCredentials={Boolean(session.itemId)}
            onSuccess={({ item }) => complete(session.attemptId, item.id)}
            onClose={connection.dismissWidget}
            onError={connection.widgetError}
            onLoadError={connection.widgetError}
          />
        </Suspense>
      )}
      {pending ? (
        <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap' }}>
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
      ) : (
        <Button
          variant="outlined"
          disabled={disabled}
          sx={{ alignSelf: 'flex-start' }}
          onClick={() => {
            setConnected(false);
            void connection.start();
          }}
        >
          {result.status === 'ready' && result.data.length > 0 ? 'Conectar outro banco' : 'Conectar banco'}
        </Button>
      )}
      {result.status === 'loading' && <Typography role="status">Consultando sincronização…</Typography>}
      {result.status === 'error' && <Alert severity="error">Não foi possível consultar a sincronização.</Alert>}
      {result.status === 'ready' &&
        (result.data.length === 0 ? (
          <Typography>Nenhum banco conectado.</Typography>
        ) : (
          <Stack component="ul" spacing={2} sx={{ m: 0, pl: 4 }}>
            {result.data.map((bank) => (
              <Stack component="li" key={bank.sourceId}>
                <Typography variant="subtitle1">
                  {bank.bankName ?? 'Conexão bancária'}
                  {bank.sandbox ? ' · Sandbox' : ''}
                </Typography>
                <Typography>
                  {bank.status === 'Pending' && bank.lastSuccessAt
                    ? 'Aguardando uma nova leitura.'
                    : (labels[bank.status] ?? 'Estado da conexão indisponível.')}
                </Typography>
                {bank.lastSuccessAt && (
                  <Typography color="text.secondary">
                    Última leitura em {dateTime.format(new Date(bank.lastSuccessAt))}
                  </Typography>
                )}
                <Button
                  size="small"
                  disabled={disabled || Boolean(pending) || !['IdentificationRequired', 'Failed', 'Ready', 'ReauthorizationRequired', 'Pending'].includes(bank.status)}
                  sx={{ alignSelf: 'flex-start' }}
                  onClick={() => {
                    setConnected(false);
                    void connection.start(bank.sourceId);
                  }}
                >
                  Reconectar {bank.bankName ?? 'banco'}
                </Button>
              </Stack>
            ))}
          </Stack>
        ))}
      <Button onClick={refresh} disabled={result.status === 'loading'} sx={{ alignSelf: 'flex-start' }}>
        Atualizar estado
      </Button>
    </Stack>
  );
}
