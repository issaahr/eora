import { Button, Stack, TextField } from '@mui/material';
import { useState } from 'react';
import { z } from 'zod';

import type { ImportItem, ReviewCardMonthBatchRequest, ReviewCardMonthRequest } from '../../types/imports';
import { monthLabel } from '../../utils/calendar';
import { BillingMonthForm } from '../common/BillingMonthForm';
import { ConfirmDialog } from '../common/ConfirmDialog';

export function BillingDateForm({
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

export function BillingMonthReview({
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

export function BillingMonthGroupActions({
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
