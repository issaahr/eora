import { Alert, Button, Stack, TextField, Typography } from '@mui/material';
import { lazy, Suspense, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { z } from 'zod';

import { useBankConnection } from '../../hooks/useBankConnection';
import { useBankSyncStatus } from '../../hooks/useBankSyncStatus';
import type { BankSyncStatus } from '../../types/imports';

const PluggyConnect = lazy(async () => ({ default: (await import('react-pluggy-connect')).PluggyConnect }));
const resumeKey = 'pluggyAttempt';

const labels: Record<BankSyncStatus['status'], string> = {
  AwaitingReconciliation: 'ReconexÃ£o em andamento. Conclua a conferÃªncia para retomar as leituras.',
  InactiveProfile: 'Esta origem pertence a outro perfil. Leituras suspensas.',
  IdentificationRequired: 'Leituras suspensas. Reconecte a origem que deseja manter para identificar o canal.',
  Pending: 'Aguardando a primeira leitura.',
  Ready: 'Ãšltima leitura concluÃ­da.',
  Failed: 'A leitura falhou. A prÃ³xima tentativa Ã© automÃ¡tica.',
  ReauthorizationRequired: 'Autorize novamente para retomar a sincronizaÃ§Ã£o.',
};

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Fortaleza',
});

export function BankSyncPanel({ onRead, personal = false }: { onRead?: () => void; personal?: boolean }) {
  const { result, refresh } = useBankSyncStatus(onRead);
  const connection = useBankConnection();
  const [params, setParams] = useSearchParams();
  const [connected, setConnected] = useState(false);
  const [linkForm, setLinkForm] = useState<{ sourceId?: string }>();
  const [itemId, setItemId] = useState('');
  const [code, setCode] = useState('');
  const [mappingText, setMappingText] = useState('');
  const [renewing, setRenewing] = useState(false);
  const mappingSchema = z.array(
    z.object({
      currentAccount: z.uuid(),
      originalAccount: z.uuid(),
      movements: z.record(z.uuid(), z.uuid()).optional(),
      window: z.object({ outsideWindow: z.array(z.uuid()).min(1), newMovements: z.array(z.uuid()).min(1) }).optional(),
    }),
  );
  function readMappings() {
    try {
      return mappingSchema.safeParse(JSON.parse(mappingText || '[]'));
    } catch {
      return mappingSchema.safeParse(null);
    }
  }
  const mapping = readMappings();
  const mappings = mappingText.trim() && mapping.success ? mapping.data : undefined;
  const mappingField = (
    <details>
      <summary>Conferir IDs que mudaram na origem</summary>
      <TextField
        fullWidth
        multiline
        label="CorrespondÃªncias confirmadas em JSON"
        value={mappingText}
        helperText={
          mapping.success
            ? 'Informe currentAccount e originalAccount. Para IDs trocados, use movements. Para uma mudanÃ§a de janela, liste os IDs antigos em window.outsideWindow e os novos em window.newMovements.'
            : 'Confira o JSON e os UUIDs informados.'
        }
        error={!mapping.success}
        onChange={(event) => setMappingText(event.target.value)}
      />
    </details>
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
    if (mapping.success && (await connection.complete({ attemptId, itemId }, code || undefined, mappings))) {
      clearReturn();
      setConnected(true);
      refresh();
    }
  }

  const session = connection.session;
  return (
    <Stack component="section" aria-labelledby="bank-sync-title" spacing={2}>
      <Typography id="bank-sync-title" component="h2" variant="h3">
        ConexÃµes bancÃ¡rias
      </Typography>
      {connection.error && <Alert severity="error">{connection.error}</Alert>}
      {connected && <Alert severity="success">VÃ­nculo concluÃ­do. A leitura serÃ¡ feita automaticamente.</Alert>}
      {session && (
        <Suspense fallback={<Typography role="status">Abrindo conexÃ£o bancÃ¡riaâ€¦</Typography>}>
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
            Autorize ou renove o banco no Meu Pluggy. No Dashboard da aplicaÃ§Ã£o, copie o ID do item compartilhado.
          </Typography>
          <TextField
            label="ID do item no Dashboard"
            value={itemId}
            onChange={(event) => setItemId(event.target.value.trim())}
          />
          <TextField
            label="CÃ³digo COMPE da instituiÃ§Ã£o, se solicitado"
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
          {(renewing || resumed.success) && mappingField}
          <TextField
            label="CÃ³digo COMPE, se solicitado"
            value={code}
            onChange={(event) => setCode(event.target.value.trim())}
          />
          <Button
            variant="outlined"
            disabled={disabled}
            onClick={() => void complete(pending.attemptId, pending.itemId)}
          >
            Concluir conexÃ£o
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
            start();
          }}
        >
          {result.status === 'ready' && result.data.length > 0 ? 'Conectar outro banco' : 'Conectar banco'}
        </Button>
      )}
      {result.status === 'loading' && <Typography role="status">Consultando sincronizaÃ§Ã£oâ€¦</Typography>}
      {result.status === 'error' && <Alert severity="error">NÃ£o foi possÃ­vel consultar a sincronizaÃ§Ã£o.</Alert>}
      {result.status === 'ready' &&
        (result.data.length === 0 ? (
          <Typography>Nenhum banco conectado.</Typography>
        ) : (
          <Stack component="ul" spacing={2} sx={{ m: 0, pl: 4 }}>
            {result.data.map((bank) => (
              <Stack component="li" key={bank.sourceId}>
                <Typography variant="subtitle1">
                  {bank.bankName ?? 'ConexÃ£o bancÃ¡ria'}
                  {bank.sandbox ? ' Â· Sandbox' : ''}
                </Typography>
                <Typography>
                  {bank.status === 'Pending' && bank.lastSuccessAt
                    ? 'Aguardando uma nova leitura.'
                    : (labels[bank.status] ?? 'Estado da conexÃ£o indisponÃ­vel.')}
                </Typography>
                {bank.institutionDeclared != null && (
                  <Typography color="text.secondary">
                    {bank.institutionDeclared
                      ? 'InstituiÃ§Ã£o informada pelo titular.'
                      : 'InstituiÃ§Ã£o identificada pelo provedor.'}
                  </Typography>
                )}
                {bank.lastSuccessAt && (
                  <Typography color="text.secondary">
                    Ãšltima leitura em {dateTime.format(new Date(bank.lastSuccessAt))}
                  </Typography>
                )}
                <Button
                  size="small"
                  disabled={
                    disabled ||
                    Boolean(pending) ||
                    !bank.canReconnect || !Object.hasOwn(labels, bank.status)
                  }
                  sx={{ alignSelf: 'flex-start' }}
                  onClick={() => {
                    start(bank.sourceId);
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
