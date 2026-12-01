import { Alert, Button, Stack, Typography } from '@mui/material';

import { useBankSyncStatus } from '../../hooks/useBankSyncStatus';
import type { BankSyncStatus } from '../../types/imports';

const labels: Record<BankSyncStatus['status'], string> = {
  Pending: 'Aguardando a primeira leitura.',
  Ready: 'Última leitura concluída.',
  Failed: 'A leitura falhou. A próxima tentativa é automática.',
  ReauthorizationRequired: 'A conexão precisa ser reautorizada pelo responsável pela homologação.',
};

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Fortaleza',
});

export function BankSyncPanel() {
  const { result, refresh } = useBankSyncStatus();
  return (
    <Stack component="section" aria-labelledby="bank-sync-title" spacing={2}>
      <Typography id="bank-sync-title" component="h2" variant="h3">
        Pluggy Sandbox
      </Typography>
      {result.status === 'loading' && <Typography role="status">Consultando sincronização…</Typography>}
      {result.status === 'error' && <Alert severity="error">Não foi possível consultar a sincronização.</Alert>}
      {result.status === 'ready' &&
        (result.data.length === 0 ? (
          <Typography>Nenhuma conexão de testes vinculada.</Typography>
        ) : (
          <Stack component="ul" spacing={2} sx={{ m: 0, pl: 4 }}>
            {result.data.map((connection) => (
              <Stack component="li" key={connection.sourceId}>
                <Typography>{labels[connection.status]}</Typography>
                {connection.lastSuccessAt && (
                  <Typography color="text.secondary">
                    Última leitura em {dateTime.format(new Date(connection.lastSuccessAt))}
                  </Typography>
                )}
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
