import { Alert, Button, Stack, TextField } from '@mui/material';
import { useState } from 'react';
import { z } from 'zod';

import { readApiFailure } from '../../services/apiFailure';

export function BillingMonthForm({
  month,
  purchaseDate,
  disabled = false,
  autoFocus = false,
  onSave,
  onCancel,
}: {
  month?: string | null;
  purchaseDate: string;
  disabled?: boolean;
  autoFocus?: boolean;
  onSave: (month: string) => Promise<unknown>;
  onCancel?: () => void;
}) {
  const [selected, setSelected] = useState(month?.slice(0, 7) ?? '');
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const min = purchaseDate.slice(0, 7);

  return (
    <Stack
      component="form"
      noValidate
      spacing={2}
      onSubmit={async (event) => {
        event.preventDefault();
        if (disabled || busy) return;
        const date = `${selected}-01`;
        if (!z.iso.date().safeParse(date).success || selected < min) {
          setError('Selecione um mês igual ou posterior ao mês da compra.');
          return;
        }
        setBusy(true);
        setError(undefined);
        try {
          await onSave(date);
        } catch (error) {
          setError(readApiFailure(error).detail || 'Não foi possível salvar o mês. Tente novamente.');
        } finally {
          setBusy(false);
        }
      }}
    >
      <TextField
        autoFocus={autoFocus}
        type="month"
        label="Mês da fatura"
        value={selected}
        disabled={disabled || busy}
        onChange={(event) => {
          setSelected(event.target.value);
          setError(undefined);
        }}
        slotProps={{ inputLabel: { shrink: true }, htmlInput: { min } }}
      />
      {error && <Alert severity="error">{error}</Alert>}
      <Stack direction="row" spacing={1}>
        <Button type="submit" variant="outlined" disabled={disabled || busy}>
          Salvar mês
        </Button>
        {onCancel && (
          <Button onClick={onCancel} disabled={busy}>
            Cancelar
          </Button>
        )}
      </Stack>
    </Stack>
  );
}
