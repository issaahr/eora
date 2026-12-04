import { Alert, Button, CircularProgress, Divider, Stack, Typography } from '@mui/material';
import { useEffect, useRef, useState } from 'react';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { FramedPanel } from '../components/common/FramedPanel';
import { BankSyncPanel } from '../components/imports/BankSyncPanel';
import { ImportBatchItems } from '../components/imports/ImportBatchItems';
import { SpreadsheetImportForm } from '../components/imports/SpreadsheetImportForm';
import { useImports } from '../hooks/useImports';
import type { ImportReviewRequest } from '../types/imports';

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Fortaleza',
});

function Loading({ label }: { label: string }) {
  return (
    <Stack role="status" direction="row" sx={{ alignItems: 'center', gap: 2 }}>
      <CircularProgress size="1em" aria-hidden="true" />
      <Typography>{label}</Typography>
    </Stack>
  );
}

export function ImportsPage({
  demoEnabled = false,
  pluggyEnabled = false,
  bankConfigurationUnavailable = false,
  personalLinkEnabled = false,
}: {
  demoEnabled?: boolean;
  personalLinkEnabled?: boolean;
  pluggyEnabled?: boolean;
  bankConfigurationUnavailable?: boolean;
}) {
  const [page, setPage] = useState(1);
  const [batchId, setBatchId] = useState<string>();
  const [uploadOpen, setUploadOpen] = useState(false);
  const [importRevision, setImportRevision] = useState(0);
  const resultHeading = useRef<HTMLHeadingElement>(null);
  const [review, setReview] = useState<{ number: number; request: ImportReviewRequest; matchLabel?: string }>();
  const imports = useImports(page, batchId);
  const matching = review?.request.decision === 'MatchExisting';
  const detail = imports.detail.status === 'ready' ? imports.detail.data : undefined;
  const lastAttempt = detail?.batch.lastAttemptAt;
  const list = imports.list.status === 'ready' ? imports.list.data : undefined;
  const canProcess =
    detail &&
    (detail.batch.pendingCount > 0 ||
      detail.items.some(({ status }) => status === 'Failed' || status === 'NeedsReview' || status === 'Provisional'));

  useEffect(() => {
    if (importRevision > 0) resultHeading.current?.focus();
  }, [importRevision]);

  function showBatch(id: string) {
    setUploadOpen(false);
    setPage(1);
    setBatchId(id);
    setImportRevision((revision) => revision + 1);
    imports.refreshList();
    imports.refreshDetail();
  }

  async function runDemo(cycle: 1 | 2) {
    const result = await imports.runDemo(cycle);
    if (result) showBatch(result.batch.id);
  }

  return (
    <FramedPanel labelledBy="imports-title">
      <Stack spacing={4}>
        <Typography id="imports-title" component="h1" variant="h1">
          Importar
        </Typography>
        {uploadOpen ? (
          <SpreadsheetImportForm onClose={() => setUploadOpen(false)} onImported={({ batch }) => showBatch(batch.id)} />
        ) : (
          <Button variant="contained" sx={{ alignSelf: { sm: 'flex-start' } }} onClick={() => setUploadOpen(true)}>
            Importar planilha
          </Button>
        )}
        {bankConfigurationUnavailable && (
          <Alert severity="warning">
            Conexão bancária indisponível. Peça ao administrador para conferir a configuração da API.
          </Alert>
        )}
        {(pluggyEnabled || personalLinkEnabled) && (
          <BankSyncPanel personal={personalLinkEnabled} onRead={imports.refreshList} />
        )}
        {demoEnabled && (
          <Stack spacing={2} component="section" aria-labelledby="demo-sync-title">
            <Typography id="demo-sync-title" component="h2" variant="h3">
              Sincronização simulada
            </Typography>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <Button variant="outlined" disabled={imports.busy} onClick={() => void runDemo(1)}>
                Simular primeira sincronização
              </Button>
              <Button variant="outlined" disabled={imports.busy} onClick={() => void runDemo(2)}>
                Simular atualização
              </Button>
            </Stack>
            {imports.demoError && (
              <Alert severity="error">Não foi possível simular a sincronização. Tente novamente.</Alert>
            )}
          </Stack>
        )}
        {imports.list.status === 'loading' && <Loading label="Carregando lotes…" />}
        {imports.list.status === 'error' && (
          <Alert severity="error" action={<Button onClick={imports.refreshList}>Tentar novamente</Button>}>
            Não foi possível carregar as importações.
          </Alert>
        )}
        {list &&
          (list.items.length === 0 ? (
            <Typography role="status">{page === 1 ? 'Nenhuma importação registrada.' : 'Página sem lotes.'}</Typography>
          ) : (
            <Stack
              component="ul"
              divider={<Divider component="li" />}
              spacing={2}
              sx={{ listStyle: 'none', p: 0, m: 0 }}
            >
              {list.items.map((batch) => (
                <Stack
                  component="li"
                  key={batch.id}
                  direction={{ xs: 'column', sm: 'row' }}
                  sx={{ gap: 2, justifyContent: 'space-between', alignItems: { xs: 'flex-start', sm: 'center' } }}
                >
                  <Stack>
                    <Typography>Lote de {dateTime.format(new Date(batch.createdAt))}</Typography>
                    <Typography color="text.secondary">
                      {batch.appliedCount}/{batch.itemCount} aplicados · {batch.pendingCount} a processar ·{' '}
                      {batch.reviewCount} em revisão · {batch.failureCount} falhas
                    </Typography>
                  </Stack>
                  <Button
                    disabled={imports.busy}
                    variant="outlined"
                    aria-pressed={batchId === batch.id}
                    onClick={() => setBatchId(batchId === batch.id ? undefined : batch.id)}
                  >
                    {batchId === batch.id ? 'Fechar lote' : 'Ver lote'}
                  </Button>
                </Stack>
              ))}
            </Stack>
          ))}
        {list && (page > 1 || list.hasNext) && (
          <Stack
            component="nav"
            aria-label="Páginas de lotes"
            direction="row"
            spacing={2}
            sx={{ alignItems: 'center' }}
          >
            <Button
              disabled={imports.busy || page === 1}
              onClick={() => {
                setBatchId(undefined);
                setPage(page - 1);
              }}
            >
              Anterior
            </Button>
            <Typography>Página {page}</Typography>
            <Button
              disabled={imports.busy || !list.hasNext}
              onClick={() => {
                setBatchId(undefined);
                setPage(page + 1);
              }}
            >
              Próxima
            </Button>
          </Stack>
        )}
        {batchId && (
          <Stack component="section" aria-labelledby="import-batch-title" spacing={3}>
            <Divider />
            <Typography id="import-batch-title" component="h2" variant="h2" ref={resultHeading} tabIndex={-1}>
              Resultado do lote
            </Typography>
            {imports.actionError && <Alert severity="error">{imports.actionError}</Alert>}
            {imports.detail.status === 'loading' && <Loading label="Carregando resultado…" />}
            {imports.detail.status === 'error' && (
              <Alert severity="error" action={<Button onClick={imports.refreshDetail}>Tentar novamente</Button>}>
                Não foi possível consultar o lote.
              </Alert>
            )}
            {detail && (
              <>
                <Stack direction={{ xs: 'column', sm: 'row' }} sx={{ gap: 2, alignItems: { sm: 'center' } }}>
                  <Typography color="text.secondary">
                    {lastAttempt
                      ? `Última tentativa em ${dateTime.format(new Date(lastAttempt))}`
                      : 'Aguardando primeira tentativa'}
                  </Typography>
                  {canProcess && (
                    <Button variant="contained" disabled={imports.busy} onClick={() => void imports.retry()}>
                      {lastAttempt ? 'Reprocessar lote' : 'Processar lote'}
                    </Button>
                  )}
                </Stack>
                {imports.busy && !review && <Loading label="Processando lote…" />}
                {detail.refresh && (
                  <Alert severity={detail.refresh.missingItems.length ? 'warning' : 'info'}>
                    Movimentos reobservados: {detail.refresh.reobserved}. Ausentes: {detail.refresh.missingItems.length}
                    .
                    {detail.refresh.missingItems.length > 0 &&
                      ` Itens preservados: ${detail.refresh.missingItems.join(', ')}. Confira as ações de revisão disponíveis em cada item.`}
                  </Alert>
                )}
                <ImportBatchItems
                  items={detail.items}
                  disabled={imports.busy}
                  onResolveSourceChange={(number, accept, version) =>
                    void imports.resolveSourceChange(number, accept, version)
                  }
                  onOpenBatch={showBatch}
                  onReviewOperation={imports.reviewOperation}
                  onConfirmBillingDate={(number, due) => void imports.confirmBillingDate(number, due)}
                  onReviewBillingMonth={imports.reviewBillingMonth}
                  onReviewBillingMonths={imports.reviewBillingMonths}
                  onReview={(item, request, matchLabel) => setReview({ number: item.number, request, matchLabel })}
                />
              </>
            )}
          </Stack>
        )}
      </Stack>
      <ConfirmDialog
        open={review !== undefined}
        title={matching ? 'Confirmar correspondência?' : 'Manter lançamento distinto?'}
        message={
          matching
            ? `O movimento será vinculado a “${review.matchLabel}” no Livro-caixa.`
            : 'O movimento será gravado como um novo lançamento no Livro-caixa.'
        }
        confirmColor="primary"
        isConfirming={imports.busy}
        onCancel={() => setReview(undefined)}
        onConfirm={() => {
          if (review) void imports.resolve(review.number, review.request).then(() => setReview(undefined));
        }}
      />
    </FramedPanel>
  );
}
