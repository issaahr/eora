import { Button, Stack, Typography } from '@mui/material';

import type { ImportItem, ImportItemReason, ImportStatus, IngestionIssueCode } from '../../types/imports';
import { forecastEvidenceLabels } from '../../utils/billingMonth';
import { monthLabel } from '../../utils/calendar';
import { formatDecimalCurrency } from '../../utils/currency';
import { importDateLabel, importLabel } from '../../utils/importPresentation';

const statuses: Record<ImportStatus, string> = {
  ReviewedOutsideLedger: 'Revisado fora do Livro-caixa',
  Pending: 'Aguardando processamento',
  Imported: 'Importado',
  AlreadyImported: 'Vinculado a um lançamento',
  Provisional: 'Fatura provisória',
  NeedsReview: 'Pendente de revisão',
  PossibleDuplicate: 'Possível duplicata',
  Invalid: 'Dados inválidos',
  Failed: 'Falha no processamento',
};

const itemTone: Record<ImportStatus, string> = {
  Pending: 'text.secondary',
  Imported: 'success.main',
  AlreadyImported: 'success.main',
  ReviewedOutsideLedger: 'text.secondary',
  Provisional: 'info.main',
  NeedsReview: 'warning.main',
  PossibleDuplicate: 'warning.main',
  Invalid: 'error.main',
  Failed: 'error.main',
};

type ImportMessageCode = ImportItemReason | IngestionIssueCode;

const messages: Partial<Record<ImportMessageCode, string>> = {
  SourceMovementChanged: 'A origem alterou os dados financeiros. Confira a operação na origem.',
  SourceChangeDismissed: 'O lançamento atual foi mantido na revisão.',
  SourceChangeSuperseded: 'Um lote mais recente substituiu esta revisão.',
  LedgerEntryRemoved: 'O lançamento vinculado foi excluído do Livro-caixa.',
  BillCoverageIncomplete: 'Confira se as cobranças da fatura e a conta pagadora estão disponíveis e reprocesse.',
  ProcessingFailed: 'Reprocesse o lote para tentar gravar este item novamente.',
  BillPaymentConflict: 'Confira o débito da conta pagadora e possíveis transferências já registradas.',
  UnlinkedAccount: 'Vincule a conta da origem a uma conta interna e reprocesse.',
  UnclassifiedAccount: 'Confirme se o vínculo é de conta bancária ou de cartão e reprocesse.',
  LedgerCurrencyUnavailable: 'Confira o valor equivalente em reais na origem.',
  UnknownBillingMonth:
    'A compra foi identificada. As datas disponíveis não determinam um único ciclo. Escolha o mês da fatura.',
  MissingCardDetails:
    'A origem não identificou a natureza do movimento de cartão. Confira a fatura e escolha o tratamento.',
  CardAdjustmentNeedsReconciliation:
    'Confira o cashback ou estorno na origem. O ajuste ainda não entrou no Livro-caixa.',
  AccountKindMismatch: 'Confira o tipo de conta vinculado à origem.',
  InvalidAmount: 'Confira se o valor é positivo e tem até duas casas decimais.',
  InvalidDescription: 'Corrija a descrição do movimento na origem.',
  InvalidMovementDate: 'Corrija a data do movimento na origem.',
};

const monthIssues: Record<NonNullable<ImportItem['monthIssue']>, string> = {
  ConflictingDates: 'As datas da origem apontam para meses diferentes. Confira a fatura e escolha o mês.',
  UnresolvedBill: 'A origem referenciou uma fatura sem vencimento disponível. Escolha o mês dessa fatura.',
  HistoricalCycleUnavailable: 'Os fechamentos da época não delimitam um único mês para esta compra. Escolha a fatura.',
};

function messageFor(code: ImportMessageCode) {
  return importLabel(messages, code, 'Confira os dados do movimento na origem.');
}

export function ImportItemHeading({ item }: { item: ImportItem }) {
  return (
    <>
      <Stack direction="row" useFlexGap sx={{ alignItems: 'baseline', flexWrap: 'wrap', gap: 2 }}>
        <Typography component="h3" sx={{ overflowWrap: 'anywhere' }}>
          {item.description || `Movimento ${item.number}`}
        </Typography>
        <Typography variant="amount">
          {item.currency === 'BRL'
            ? formatDecimalCurrency(item.amountDecimal)
            : `${item.amountDecimal} ${item.currency}`}{' '}
          · {importDateLabel(item.date)}
        </Typography>
        <Typography
          variant="body2"
          sx={{ border: 1, px: 2, color: importLabel(itemTone, item.status, 'text.secondary') }}
        >
          {importLabel(statuses, item.status, 'Estado indisponível')}
        </Typography>
      </Stack>
      {item.status === 'Provisional' && item.forecastBillingMonth && (
        <Typography color="text.secondary">
          Previsão de fatura para {monthLabel(item.forecastBillingMonth.slice(0, 7))}.
          {item.billingForecastEvidence &&
            ` ${importLabel(forecastEvidenceLabels, item.billingForecastEvidence, 'Fundamento da previsão indisponível.')}`}
        </Typography>
      )}
      {item.status !== 'Provisional' && item.billingMonthReview?.month && (
        <Typography color="text.secondary">
          Mês da fatura · {monthLabel(item.billingMonthReview.month.slice(0, 7))}
        </Typography>
      )}
    </>
  );
}

export function ImportItemMessages({ item, onOpenBatch }: { item: ImportItem; onOpenBatch(id: string): void }) {
  return (
    <>
      {item.reason && item.reason !== 'PossibleDuplicate' && (
        <Typography color="text.secondary">{messageFor(item.reason)}</Typography>
      )}
      {!item.reason &&
        item.issues.map(({ code, field }) => (
          <Typography key={`${field}:${code}`} color="text.secondary">
            {code === 'UnknownBillingMonth' && item.canConfirmBillingDate
              ? 'Informe o vencimento confirmado da fatura que contém esta cobrança.'
              : code === 'UnknownBillingMonth' && item.monthIssue
                ? importLabel(monthIssues, item.monthIssue, messageFor(code))
                : messageFor(code)}
          </Typography>
        ))}
      {item.currentReviewBatch && (
        <Button onClick={() => onOpenBatch(item.currentReviewBatch!)}>Abrir revisão mais recente</Button>
      )}
      {item.sourceStatementMonth && (
        <Typography>Fatura identificada pela origem · {monthLabel(item.sourceStatementMonth.slice(0, 7))}</Typography>
      )}
    </>
  );
}
