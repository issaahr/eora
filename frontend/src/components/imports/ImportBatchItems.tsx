import { Button, Stack, TextField, Typography } from '@mui/material';
import { useState } from 'react';
import { z } from 'zod';

import type {
  CardOperationDecision,
  ImportItem,
  ImportItemReason,
  ImportReviewRequest,
  ImportSourceChange,
  ImportStatus,
  IngestionIssueCode,
  ReviewCardMonthBatchRequest,
  ReviewCardMonthRequest,
} from '../../types/imports';
import { forecastEvidenceLabels } from '../../utils/billingMonth';
import { monthLabel } from '../../utils/calendar';
import { formatDecimalCurrency } from '../../utils/currency';
import { BillingMonthForm } from '../common/BillingMonthForm';
import { ConfirmDialog } from '../common/ConfirmDialog';
import { FramedPanel } from '../common/FramedPanel';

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
  return Object.prototype.hasOwnProperty.call(messages, code)
    ? messages[code]
    : 'Confira os dados do movimento na origem.';
}

function dateLabel(value: string) {
  return value === '0001-01-01' ? 'Data indisponível' : value.split('-').reverse().join('/');
}

function FinancialValues({ label, value }: { label: string; value: ImportSourceChange['current'] }) {
  return (
    <Typography>
      {label}
      {value.description && ` · ${value.description}`} · {formatDecimalCurrency(value.amountDecimal)} ·{' '}
      {value.date ? dateLabel(value.date) : 'Sem data'}
      {value.billingDueDate && ` · Vencimento em ${dateLabel(value.billingDueDate)}`}
      {value.reviewedBillingMonth && ` · Mês confirmado em ${monthLabel(value.reviewedBillingMonth.slice(0, 7))}`}
      {value.billingForecastMonth &&
        !value.reviewedBillingMonth &&
        ` · Mês estimado em ${monthLabel(value.billingForecastMonth.slice(0, 7))}`}
    </Typography>
  );
}

function SourceChangeActions({
  change,
  disabled,
  onResolve,
}: {
  change: ImportSourceChange;
  disabled: boolean;
  onResolve: (acceptUpdate: boolean, version: number) => void;
}) {
  return (
    <Stack spacing={1}>
      <FinancialValues label="Lançamento atual" value={change.current} />
      <FinancialValues label="Valor na origem" value={change.proposed} />
      <Stack direction="row" sx={{ flexWrap: 'wrap', gap: 1 }}>
        <Button disabled={disabled} onClick={() => onResolve(false, change.version)}>
          Manter lançamento atual
        </Button>
        <Button variant="outlined" disabled={disabled} onClick={() => onResolve(true, change.version)}>
          Aplicar alteração da origem
        </Button>
      </Stack>
    </Stack>
  );
}

function BillingDateForm({
  item,
  disabled,
  onConfirm,
}: {
  item: ImportItem;
  disabled: boolean;
  onConfirm: (number: number, billingDueDate: string) => void;
}) {
  const [date, setDate] = useState('');
  const [error, setError] = useState<string>();
  return (
    <Stack
      component="form"
      noValidate
      direction={{ xs: 'column', sm: 'row' }}
      spacing={2}
      sx={{ alignItems: { sm: 'flex-start' } }}
      onSubmit={(event) => {
        event.preventDefault();
        if (disabled) return;
        if (!z.iso.date().safeParse(date).success || date < item.date) {
          setError('Informe um vencimento igual ou posterior à data da compra.');
          return;
        }
        setError(undefined);
        onConfirm(item.number, date);
      }}
    >
      <TextField
        type="date"
        label="Vencimento da fatura"
        value={date}
        disabled={disabled}
        error={Boolean(error)}
        helperText={error}
        slotProps={{ inputLabel: { shrink: true }, htmlInput: { min: item.date } }}
        onChange={(event) => {
          setDate(event.target.value);
          setError(undefined);
        }}
      />
      <Button type="submit" variant="outlined" disabled={disabled}>
        Confirmar vencimento
      </Button>
    </Stack>
  );
}

function BillingMonthReview({
  option,
  disabled,
  onSave,
}: {
  option: NonNullable<ImportItem['billingMonthReview']>;
  disabled: boolean;
  onSave: (request: ReviewCardMonthRequest) => Promise<boolean>;
}) {
  const [mode, setMode] = useState<'idle' | 'editing' | 'cancelled'>('idle');
  if (mode !== 'editing')
    return (
      <Button
        autoFocus={mode === 'cancelled'}
        size="small"
        onClick={() => setMode('editing')}
        disabled={disabled}
        sx={{ alignSelf: 'flex-start' }}
      >
        {option.month ? 'Alterar ou confirmar mês' : 'Associar mês da fatura'}
      </Button>
    );

  return (
    <BillingMonthForm
      autoFocus
      month={option.month}
      purchaseDate={option.purchaseDate}
      disabled={disabled}
      onCancel={() => setMode('cancelled')}
      onSave={async (month) => {
        if (await onSave({ month, version: option.version })) setMode('idle');
      }}
    />
  );
}

function BillingMonthGroupActions({
  items,
  disabled,
  onSave,
}: {
  items: ImportItem[];
  disabled: boolean;
  onSave: (request: ReviewCardMonthBatchRequest) => Promise<boolean>;
}) {
  const [selectedMonth, setSelectedMonth] = useState<string>();
  const groups = new Map<string, ImportItem[]>();
  for (const item of items) {
    const option = item.billingMonthReview;
    if (item.status !== 'Provisional' || !option?.month || option.month !== item.forecastBillingMonth) continue;
    const group = groups.get(option.month) ?? [];
    group.push(item);
    groups.set(option.month, group);
  }
  const selected = selectedMonth ? groups.get(selectedMonth) : undefined;
  const available = [...groups].filter(([, group]) => group.length > 1);
  if (available.length === 0) return null;

  return (
    <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap' }}>
      {available.map(([month, group]) => (
        <Button key={month} size="small" disabled={disabled} onClick={() => setSelectedMonth(month)}>
          Confirmar {group.length} compras em {monthLabel(month.slice(0, 7))}
        </Button>
      ))}
      {selectedMonth && selected && (
        <ConfirmDialog
          open
          title="Confirmar mês das compras"
          message={selected.map((item) => item.description || `Movimento ${item.number}`).join(' · ')}
          confirmColor="primary"
          confirmLabel="Confirmar mês"
          isConfirming={disabled}
          onCancel={() => setSelectedMonth(undefined)}
          onConfirm={() =>
            void onSave({
              month: selectedMonth,
              items: selected.map((item) => ({
                number: item.number,
                version: item.billingMonthReview?.version ?? null,
              })),
            }).then((saved) => {
              if (saved) setSelectedMonth(undefined);
            })
          }
        />
      )}
    </Stack>
  );
}

const operationLabels: Record<CardOperationDecision, string> = {
  Purchase: 'Compra no cartão',
  CreditCashback: 'Cashback como receita',
  RecordBillPayment: 'Pagamento de fatura fora do consolidado',
  RecordReversal: 'Estorno fora do consolidado',
  RecordAdjustment: 'Ajuste fora do consolidado',
};

export function ImportBatchItems({
  items,
  disabled,
  onReview,
  onConfirmBillingDate,
  onReviewOperation,
  onOpenBatch,
  onReviewBillingMonth,
  onReviewBillingMonths,
  onResolveSourceChange,
}: {
  items: ImportItem[];
  disabled: boolean;
  onResolveSourceChange: (number: number, acceptUpdate: boolean, version: number) => void;
  onReview: (item: ImportItem, request: ImportReviewRequest, matchLabel?: string) => void;
  onOpenBatch: (id: string) => void;
  onReviewOperation: (number: number, decision: CardOperationDecision) => Promise<boolean>;
  onConfirmBillingDate: (number: number, billingDueDate: string) => void;
  onReviewBillingMonth: (number: number, request: ReviewCardMonthRequest) => Promise<boolean>;
  onReviewBillingMonths: (request: ReviewCardMonthBatchRequest) => Promise<boolean>;
}) {
  const [showCompleted, setShowCompleted] = useState(false);
  const isCompleted = ({ status }: ImportItem) =>
    status === 'Imported' || status === 'AlreadyImported' || status === 'ReviewedOutsideLedger';
  const completed = items.filter(isCompleted);
  const outstanding = items.filter((item) => !isCompleted(item));
  const visible = showCompleted ? [...outstanding, ...completed] : outstanding;
  return (
    <Stack spacing={2}>
      <BillingMonthGroupActions items={items} disabled={disabled} onSave={onReviewBillingMonths} />
      <Stack component="ul" spacing={5} sx={{ listStyle: 'none', p: 0, m: 0 }}>
        {visible.map((item) => (
          <li key={item.number}>
            <FramedPanel labelledBy={`movement-${item.number}`}>
              <Stack spacing={2}>
                <Stack
                  direction={{ xs: 'column', sm: 'row' }}
                  sx={{ justifyContent: 'space-between', alignItems: { sm: 'baseline' }, gap: 2 }}
                >
                  <Typography
                    id={`movement-${item.number}`}
                    component="h2"
                    variant="h6"
                    sx={{ overflowWrap: 'anywhere' }}
                  >
                    {item.description || `Movimento ${item.number}`}
                  </Typography>
                  <Typography
                    sx={{ alignSelf: 'flex-start', border: 1, px: 2, color: itemTone[item.status] ?? 'text.secondary' }}
                  >
                    {Object.prototype.hasOwnProperty.call(statuses, item.status)
                      ? statuses[item.status]
                      : 'Estado indisponível'}
                  </Typography>
                </Stack>
                <Typography variant="amount">
                  {item.currency === 'BRL'
                    ? formatDecimalCurrency(item.amountDecimal)
                    : `${item.amountDecimal} ${item.currency}`}{' '}
                  · {dateLabel(item.date)}
                </Typography>
                {item.status === 'Provisional' && item.forecastBillingMonth && (
                  <Typography color="text.secondary">
                    Previsão de fatura para {monthLabel(item.forecastBillingMonth.slice(0, 7))}.
                    {item.billingForecastEvidence && ` ${forecastEvidenceLabels[item.billingForecastEvidence]}`}
                  </Typography>
                )}
                {item.status !== 'Provisional' && item.billingMonthReview?.month && (
                  <Typography color="text.secondary">
                    Mês da fatura · {monthLabel(item.billingMonthReview.month.slice(0, 7))}
                  </Typography>
                )}
                {item.billingMonthReview && (
                  <BillingMonthReview
                    option={item.billingMonthReview}
                    disabled={disabled}
                    onSave={(request) => onReviewBillingMonth(item.number, request)}
                  />
                )}
                {item.reason && item.reason !== 'PossibleDuplicate' && (
                  <Typography color="text.secondary">{messageFor(item.reason)}</Typography>
                )}
                {!item.reason &&
                  item.issues.map(({ code, field }) => (
                    <Typography key={`${field}:${code}`} color="text.secondary">
                      {code === 'UnknownBillingMonth' && item.canConfirmBillingDate
                        ? 'Informe o vencimento confirmado da fatura que contém esta cobrança.'
                        : code === 'UnknownBillingMonth' && item.monthIssue
                          ? (monthIssues[item.monthIssue] ?? messageFor(code))
                          : messageFor(code)}
                    </Typography>
                  ))}
                {item.currentReviewBatch && (
                  <Button onClick={() => onOpenBatch(item.currentReviewBatch!)}>Abrir revisão mais recente</Button>
                )}
                {item.sourceStatementMonth && (
                  <Typography>
                    Fatura identificada pela origem · {monthLabel(item.sourceStatementMonth.slice(0, 7))}
                  </Typography>
                )}
                {item.reviewedOperation && (
                  <Typography>
                    Decisão registrada · {operationLabels[item.reviewedOperation] ?? 'Natureza revisada'}
                  </Typography>
                )}
                {item.operationChoices?.length ? (
                  <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap' }}>
                    {item.operationChoices
                      .filter((decision) => Object.prototype.hasOwnProperty.call(operationLabels, decision))
                      .map((decision) => (
                        <Button
                          key={decision}
                          disabled={disabled}
                          onClick={() => void onReviewOperation(item.number, decision)}
                        >
                          {operationLabels[decision]}
                        </Button>
                      ))}
                  </Stack>
                ) : null}
                {item.canConfirmBillingDate &&
                  !item.reason &&
                  item.issues.some(({ code }) => code === 'UnknownBillingMonth') && (
                    <BillingDateForm item={item} disabled={disabled} onConfirm={onConfirmBillingDate} />
                  )}
                {item.sourceChange && (
                  <SourceChangeActions
                    change={item.sourceChange}
                    disabled={disabled}
                    onResolve={(accept, version) => onResolveSourceChange(item.number, accept, version)}
                  />
                )}
                {item.status === 'PossibleDuplicate' && (
                  <Stack spacing={2}>
                    {item.matches.length === 0 && (
                      <Typography>
                        As correspondências mudaram. Para registrar um novo lançamento, escolha Manter distinto.
                      </Typography>
                    )}
                    {item.matches.map((match) => (
                      <Stack
                        key={match.id}
                        sx={{
                          display: 'grid',
                          gap: 2,
                          gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0,1fr))' },
                        }}
                      >
                        <Stack sx={{ border: 1, borderColor: 'divider', p: 2, minWidth: 0 }}>
                          <Typography variant="button">Lançamento no Livro-caixa</Typography>
                          <Typography sx={{ overflowWrap: 'anywhere' }}>
                            {match.description} · {formatDecimalCurrency(match.amountDecimal)}
                            {match.isStricken && ' · Lançamento riscado'}
                            {match.date && ` · ${dateLabel(match.date)}`}
                            {match.billingDueDateToApply &&
                              ` · Ao vincular, fatura de ${dateLabel(match.billingDueDateToApply)}`}
                          </Typography>
                        </Stack>
                        <Stack sx={{ border: 1, borderColor: 'divider', p: 2, minWidth: 0 }}>
                          <Typography variant="button">Movimento na origem</Typography>
                          <Typography>
                            {item.description} ·{' '}
                            {item.currency === 'BRL'
                              ? formatDecimalCurrency(item.amountDecimal)
                              : `${item.amountDecimal} ${item.currency}`}
                          </Typography>
                        </Stack>
                        <Button
                          sx={{ gridColumn: { sm: 2 } }}
                          variant="contained"
                          disabled={disabled}
                          onClick={() =>
                            onReview(
                              item,
                              { decision: 'MatchExisting', transactionId: match.id },
                              match.isStricken ? match.description + ' (riscado)' : match.description,
                            )
                          }
                        >
                          Confirmar correspondência
                        </Button>
                      </Stack>
                    ))}
                    <Button
                      variant="outlined"
                      sx={{ alignSelf: 'start' }}
                      disabled={disabled}
                      onClick={() => onReview(item, { decision: 'KeepSeparate' })}
                    >
                      Manter distinto
                    </Button>
                  </Stack>
                )}
              </Stack>
            </FramedPanel>
          </li>
        ))}
      </Stack>
      {outstanding.length === 0 && (
        <Typography role="status">
          {items.length ? 'Nenhuma pendência neste lote.' : 'Nenhum movimento neste lote.'}
        </Typography>
      )}
      {completed.length > 0 && (
        <Button
          aria-expanded={showCompleted}
          onClick={() => setShowCompleted(!showCompleted)}
          sx={{ alignSelf: 'flex-start' }}
        >
          {showCompleted ? 'Ocultar' : 'Mostrar'}{' '}
          {completed.length === 1 ? 'movimento concluído' : 'movimentos concluídos'} ({completed.length})
        </Button>
      )}
    </Stack>
  );
}
