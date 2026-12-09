import { Button, Stack, Typography } from '@mui/material';

import type { ImportSourceChange } from '../../types/imports';
import { monthLabel } from '../../utils/calendar';
import { formatDecimalCurrency } from '../../utils/currency';
import { importDateLabel } from '../../utils/importPresentation';

function FinancialValues({ label, value }: { label: string; value: ImportSourceChange['current'] }) {
  return (
    <Typography>
      {label}
      {value.description && ` · ${value.description}`} · {formatDecimalCurrency(value.amountDecimal)} ·{' '}
      {value.date ? importDateLabel(value.date) : 'Sem data'}
      {value.billingDueDate && ` · Vencimento em ${importDateLabel(value.billingDueDate)}`}
      {value.reviewedBillingMonth && ` · Mês confirmado em ${monthLabel(value.reviewedBillingMonth.slice(0, 7))}`}
      {value.billingForecastMonth &&
        !value.reviewedBillingMonth &&
        ` · Mês estimado em ${monthLabel(value.billingForecastMonth.slice(0, 7))}`}
    </Typography>
  );
}

export function SourceChangeActions({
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
