import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Box, Button, Stack, TextField, Typography } from '@mui/material';
import { useState } from 'react';
import { useForm } from 'react-hook-form';

import { useSavingsTransfers } from '../../hooks/useSavingsGoals';
import { savingsContributionSchema } from '../../schemas/savingsGoalSchema';
import { savingsGoalConflict } from '../../services/savingsGoalService';
import type { ContributionRequest, SavingsContribution, SavingsTransfer } from '../../types/savingsGoal';
import { formatDecimalCurrency } from '../../utils/currency';
import { FormDialog } from '../common/FormDialog';

function transferLabel(transfer: SavingsTransfer) {
  return `${transfer.description} · ${transfer.date.split('-').reverse().join('/')} · ${formatDecimalCurrency(transfer.amountDecimal)}`;
}

function TransferOptions({ disabled, onSelect }: { disabled: boolean; onSelect(transfer: SavingsTransfer): void }) {
  const [page, setPage] = useState(1);
  const { result, retry } = useSavingsTransfers(page);
  return (
    <Stack spacing={2}>
      {result.status === 'loading' && <Typography role="status">Carregando transferências…</Typography>}
      {result.status === 'error' && (
        <Alert
          severity="error"
          action={
            <Button onClick={retry} disabled={disabled}>
              Tentar novamente
            </Button>
          }
        >
          Não foi possível carregar as transferências.
        </Alert>
      )}
      {result.status === 'ready' && (
        <>
          {result.data.items.length === 0 && <Typography>Nenhuma transferência disponível nesta página.</Typography>}
          {result.data.items.map((transfer) => (
            <Button
              key={transfer.id}
              variant="outlined"
              disabled={disabled}
              onClick={() => onSelect(transfer)}
              sx={{ justifyContent: 'flex-start', textAlign: 'left', overflowWrap: 'anywhere' }}
            >
              {transferLabel(transfer)}
            </Button>
          ))}
        </>
      )}
      <Stack direction="row" spacing={1}>
        <Button disabled={disabled || page === 1} onClick={() => setPage(page - 1)}>
          Anterior
        </Button>
        <Button
          disabled={disabled || result.status !== 'ready' || !result.data.hasNext}
          onClick={() => setPage(page + 1)}
        >
          Próxima
        </Button>
      </Stack>
    </Stack>
  );
}

interface Props {
  contribution?: SavingsContribution;
  onClose(): void;
  onSave(id: string, request: ContributionRequest, version?: string): Promise<void>;
}

export function SavingsContributionForm({ contribution, onClose, onSave }: Props) {
  const [id] = useState(() => contribution?.id ?? crypto.randomUUID());
  const [transfer, setTransfer] = useState(contribution?.transfer ?? null);
  const [choosing, setChoosing] = useState(false);
  const [error, setError] = useState('');
  const { register, handleSubmit, formState } = useForm({
    resolver: zodResolver(savingsContributionSchema),
    defaultValues: { amount: contribution?.amountDecimal.replace('.', ',') ?? '' },
  });
  const { ref, ...amount } = register('amount');
  const busy = formState.isSubmitting;
  const submit = handleSubmit(async ({ amount }) => {
    setError('');
    try {
      await onSave(id, { amount, transferId: transfer?.id ?? null }, contribution?.version);
    } catch (cause) {
      setError(
        savingsGoalConflict(cause)
          ? 'O aporte ou a transferência mudou. Confira os dados atuais e selecione uma transferência disponível.'
          : 'Não foi possível salvar o aporte. Tente novamente.',
      );
    }
  });

  return (
    <FormDialog
      title={contribution ? 'Corrigir aporte' : 'Novo aporte'}
      submitLabel="Salvar aporte"
      busy={busy}
      onClose={onClose}
      onSubmit={submit}
    >
      {error && <Alert severity="error">{error}</Alert>}
      <TextField
        {...amount}
        inputRef={ref}
        label="Valor do aporte (R$)"
        autoFocus
        disabled={busy}
        slotProps={{ htmlInput: { inputMode: 'decimal' } }}
        error={!!formState.errors.amount}
        helperText={formState.errors.amount?.message}
      />
      <Box>
        <Typography sx={{ overflowWrap: 'anywhere' }}>
          {transfer ? transferLabel(transfer) : 'Sem transferência vinculada'}
        </Typography>
        <Stack direction="row" useFlexGap sx={{ gap: 1, flexWrap: 'wrap' }}>
          <Button disabled={busy} aria-expanded={choosing} onClick={() => setChoosing(!choosing)}>
            {choosing ? 'Fechar seleção' : transfer ? 'Trocar transferência' : 'Vincular transferência'}
          </Button>
          {transfer && (
            <Button disabled={busy} onClick={() => setTransfer(null)}>
              Desvincular transferência
            </Button>
          )}
        </Stack>
      </Box>
      {choosing && (
        <TransferOptions
          disabled={busy}
          onSelect={(selected) => {
            setTransfer(selected);
            setChoosing(false);
          }}
        />
      )}
    </FormDialog>
  );
}
