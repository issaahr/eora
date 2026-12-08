import { Alert, Box, Button, CircularProgress, Stack, Typography } from '@mui/material';
import { visuallyHidden } from '@mui/utils';
import { useEffect, useRef, useState } from 'react';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { FramedPanel } from '../components/common/FramedPanel';
import { RetryButton } from '../components/common/RetryButton';
import { BankSyncPanel } from '../components/imports/BankSyncPanel';
import { ImportBatchItems } from '../components/imports/ImportBatchItems';
import { SpreadsheetImportForm } from '../components/imports/SpreadsheetImportForm';
import { useImports } from '../hooks/useImports';
import { eoraTokens } from '../theme/eoraTokens';
import type { ImportReviewRequest } from '../types/imports';

const panelTitle = { pb: 2, borderBottom: eoraTokens.summary.panelRule, borderColor: 'text.primary' };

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
  const [uploadRevision, setUploadRevision] = useState(0);
  const [importRevision, setImportRevision] = useState(0);
  const recentHeading = useRef<HTMLHeadingElement>(null);
  const lastBatchButton = useRef<HTMLButtonElement | null>(null);
  const focusAfterReview = useRef(false);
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
    if (!importRevision) return;
    if (batchId) resultHeading.current?.focus();
    else (lastBatchButton.current?.isConnected ? lastBatchButton.current : recentHeading.current)?.focus();
  }, [importRevision, batchId]);

  async function finishBatchAction(action: Promise<boolean>) {
    const heading = resultHeading.current;
    const trigger = document.activeElement;
    const saved = await action;
    if (heading?.isConnected && (document.activeElement === trigger || document.activeElement === document.body)) {
      setImportRevision((revision) => revision + 1);
    }
    return saved;
  }

  function changePage(next: number) {
    recentHeading.current?.focus();
    setPage(next);
  }

  function showBatch(id: string) {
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
    <Stack>
      <Typography component="h1" hidden={Boolean(batchId)} sx={visuallyHidden}>
        Importar
      </Typography>
      <Box
        sx={{
          display: batchId ? 'none' : 'grid',
          gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'minmax(0, 57fr) minmax(0, 43fr)' },
          gap: { xs: 5, md: 6 },
          alignItems: 'start',
        }}
      >
        <Stack spacing={5} sx={{ minWidth: 0 }}>
          {(bankConfigurationUnavailable || pluggyEnabled || personalLinkEnabled || demoEnabled) && (
            <FramedPanel labelledBy="bank-panel-title">
              <Stack spacing={3}>
                <Typography component="h2" id="bank-panel-title" variant="button" sx={panelTitle}>
                  Conexão bancária
                </Typography>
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
              </Stack>
            </FramedPanel>
          )}
          <FramedPanel labelledBy="spreadsheet-panel-title">
            <Stack spacing={3}>
              <Typography component="h2" id="spreadsheet-panel-title" variant="button" sx={panelTitle}>
                Importar planilha
              </Typography>
              <SpreadsheetImportForm
                key={uploadRevision}
                onImported={({ batch }) => {
                  setUploadRevision((value) => value + 1);
                  showBatch(batch.id);
                }}
              />
            </Stack>
          </FramedPanel>
        </Stack>
        <FramedPanel labelledBy="recent-batches-title">
          <Stack spacing={3} sx={{ minHeight: { md: 'calc(100dvh - 10rem)' } }}>
            <Typography
              component="h2"
              id="recent-batches-title"
              ref={recentHeading}
              tabIndex={-1}
              variant="button"
              sx={panelTitle}
            >
              Lotes recentes
            </Typography>
            {imports.list.status === 'loading' && <Loading label="Carregando lotes…" />}
            {imports.list.status === 'error' && (
              <Alert
                severity="error"
                action={<RetryButton headingId="recent-batches-title" onRetry={imports.refreshList} />}
              >
                Não foi possível carregar as importações.
              </Alert>
            )}
            {list &&
              (list.items.length === 0 ? (
                <Typography role="status">
                  {page === 1 ? 'Nenhuma importação registrada.' : 'Página sem lotes.'}
                </Typography>
              ) : (
                <Stack
                  component="ul"
                  spacing={2}
                  sx={{ listStyle: 'none', p: 0, m: 0, '& > li:last-child': { borderBottom: 0 } }}
                >
                  {list.items.map((batch) => (
                    <Stack
                      component="li"
                      key={batch.id}
                      spacing={1}
                      sx={{ py: 2, borderBottom: 1, borderColor: 'divider' }}
                    >
                      <Stack
                        direction="row"
                        sx={{ alignItems: 'baseline', justifyContent: 'space-between', flexWrap: 'wrap', gap: 1 }}
                      >
                        <Typography component="time" dateTime={batch.createdAt}>
                          Lote de {dateTime.format(new Date(batch.createdAt))}
                        </Typography>
                        <Button
                          disabled={imports.busy}
                          sx={{ flexShrink: 0, textDecoration: 'underline', textUnderlineOffset: '0.2em' }}
                          onClick={(event) => {
                            lastBatchButton.current = event.currentTarget;
                            setBatchId(batch.id);
                            setImportRevision((value) => value + 1);
                          }}
                        >
                          Ver lote
                        </Button>
                      </Stack>
                      <Typography
                        sx={{
                          px: 2,
                          py: 1,
                          border: '1px solid',
                          overflowWrap: 'anywhere',
                          color: batch.failureCount
                            ? 'error.main'
                            : batch.reviewCount || batch.pendingCount
                              ? 'warning.main'
                              : 'success.main',
                        }}
                      >
                        <span aria-hidden="true">
                          {batch.failureCount ? '×' : batch.reviewCount || batch.pendingCount ? '!' : '✓'}{' '}
                        </span>
                        {[
                          batch.failureCount > 0 && `${batch.failureCount} com falha`,
                          batch.reviewCount > 0 && `${batch.reviewCount} em revisão`,
                          batch.pendingCount > 0 && `${batch.pendingCount} a processar`,
                          `${batch.appliedCount} ${batch.appliedCount === 1 ? 'aplicado' : 'aplicados'} de ${batch.itemCount}`,
                        ]
                          .filter(Boolean)
                          .join(' · ')}
                      </Typography>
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
                sx={{ justifyContent: 'space-between', pt: 4, flex: 1, alignItems: 'flex-end' }}
              >
                <Button
                  variant="outlined"
                  aria-label="Anterior"
                  disabled={imports.busy || page === 1}
                  onClick={() => changePage(page - 1)}
                >
                  ‹
                </Button>
                <Typography color="text.secondary" sx={{ fontStyle: 'italic', alignSelf: 'end', pb: 2 }}>
                  Página {page}
                </Typography>
                <Button
                  variant="outlined"
                  aria-label="Próxima"
                  disabled={imports.busy || !list.hasNext}
                  onClick={() => changePage(page + 1)}
                >
                  ›
                </Button>
              </Stack>
            )}
          </Stack>
        </FramedPanel>
      </Box>
      {batchId && (
        <Stack key={batchId} spacing={4}>
          <Stack direction="row" sx={{ alignItems: 'center', gap: 3, flexWrap: 'wrap' }}>
            <Button onClick={() => setBatchId(undefined)}>‹ Voltar para Importar</Button>
            <Typography id="import-batch-title" component="h1" variant="h1" ref={resultHeading} tabIndex={-1}>
              Resultado do lote
            </Typography>
          </Stack>
          {imports.actionError && <Alert severity="error">{imports.actionError}</Alert>}
          {imports.detail.status === 'loading' && <Loading label="Carregando resultado…" />}
          {imports.detail.status === 'error' && (
            <Alert
              severity="error"
              action={<RetryButton headingId="import-batch-title" onRetry={imports.refreshDetail} />}
            >
              Não foi possível consultar o lote.
            </Alert>
          )}
          {detail && (
            <Box
              sx={{
                display: 'grid',
                alignItems: 'start',
                gap: 6,
                gridTemplateColumns: { xs: 'minmax(0,1fr)', md: 'minmax(0, 1fr) minmax(0, 2.6fr)' },
              }}
            >
              <FramedPanel labelledBy="batch-summary">
                <Stack spacing={3}>
                  <Typography id="batch-summary" component="h2" variant="button" sx={panelTitle}>
                    Resumo do lote
                  </Typography>
                  <Typography>
                    {dateTime.format(new Date(detail.batch.createdAt))} · {detail.batch.itemCount}{' '}
                    {detail.batch.itemCount === 1 ? 'movimento' : 'movimentos'} · {detail.batch.appliedCount}{' '}
                    {detail.batch.appliedCount === 1 ? 'aplicado' : 'aplicados'}
                  </Typography>
                  {detail.batch.reviewCount > 0 && (
                    <Typography color="warning.main">{detail.batch.reviewCount} em revisão</Typography>
                  )}
                  {detail.batch.failureCount > 0 && (
                    <Typography color="error.main">{detail.batch.failureCount} com falha</Typography>
                  )}
                  {detail.batch.pendingCount > 0 && <Typography>{detail.batch.pendingCount} a processar</Typography>}
                  <Stack sx={{ gap: 2 }}>
                    <Typography color="text.secondary">
                      {lastAttempt
                        ? `Última tentativa em ${dateTime.format(new Date(lastAttempt))}`
                        : 'Aguardando primeira tentativa'}
                    </Typography>
                    {canProcess && (
                      <Button
                        variant="contained"
                        disabled={imports.busy}
                        onClick={() => void finishBatchAction(imports.retry())}
                      >
                        {lastAttempt ? 'Reprocessar lote' : 'Processar lote'}
                      </Button>
                    )}
                  </Stack>
                  {imports.busy && !review && <Loading label="Processando lote…" />}
                  {detail.refresh && (
                    <Alert severity={detail.refresh.missingItems.length ? 'warning' : 'info'}>
                      Movimentos reobservados: {detail.refresh.reobserved}. Ausentes:{' '}
                      {detail.refresh.missingItems.length}.
                      {detail.refresh.missingItems.length > 0 &&
                        ` Itens preservados: ${detail.refresh.missingItems.join(', ')}. Confira as ações de revisão disponíveis em cada item.`}
                    </Alert>
                  )}
                </Stack>
              </FramedPanel>
              <ImportBatchItems
                key={batchId}
                items={detail.items}
                disabled={imports.busy}
                onResolveSourceChange={(number, accept, version) =>
                  void finishBatchAction(imports.resolveSourceChange(number, accept, version))
                }
                onOpenBatch={showBatch}
                onReviewOperation={(number, decision) => finishBatchAction(imports.reviewOperation(number, decision))}
                onConfirmBillingDate={(number, due) => void finishBatchAction(imports.confirmBillingDate(number, due))}
                onReviewBillingMonth={(number, request) =>
                  finishBatchAction(imports.reviewBillingMonth(number, request))
                }
                onReviewBillingMonths={(request) => finishBatchAction(imports.reviewBillingMonths(request))}
                onReview={(item, request, matchLabel) => setReview({ number: item.number, request, matchLabel })}
              />
            </Box>
          )}
        </Stack>
      )}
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
        onExited={() => {
          if (focusAfterReview.current) {
            focusAfterReview.current = false;
            resultHeading.current?.focus();
          }
        }}
        onConfirm={() => {
          if (review)
            void imports.resolve(review.number, review.request).then(() => {
              focusAfterReview.current = true;
              setReview(undefined);
            });
        }}
      />
    </Stack>
  );
}
