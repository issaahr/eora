import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, TextField } from '@mui/material';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';

import { savingsGoalSchema } from '../../schemas/savingsGoalSchema';
import { savingsGoalConflict } from '../../services/savingsGoalService';
import type { SavingsGoal, SavingsGoalRequest } from '../../types/savingsGoal';
import { FormDialog } from '../common/FormDialog';

interface Props {
  goal?: SavingsGoal;
  onClose(): void;
  onSave(request: SavingsGoalRequest, creationKey: string): Promise<void>;
}

export function SavingsGoalForm({ goal, onClose, onSave }: Props) {
  const [error, setError] = useState('');
  const [creationKey] = useState(() => crypto.randomUUID());
  const { control, formState, handleSubmit } = useForm({
    resolver: zodResolver(savingsGoalSchema),
    defaultValues: {
      name: goal?.name ?? '',
      targetAmount: goal?.targetAmountDecimal.replace('.', ',') ?? '',
      targetDate: goal?.targetDate ?? '',
    },
  });
  const submit = handleSubmit(async (request) => {
    setError('');
    try {
      await onSave(request, creationKey);
    } catch (cause) {
      if (!savingsGoalConflict(cause)) {
        setError('Não foi possível salvar a meta. Tente novamente.');
      } else if (goal) {
        setError('A meta mudou em outra sessão. Feche o formulário e confira os dados atualizados.');
      } else {
        setError('Já existe uma meta para esta tentativa. Feche o formulário e confira a lista.');
      }
    }
  });

  return (
    <FormDialog
      title={goal ? 'Editar meta' : 'Nova meta'}
      submitLabel="Salvar meta"
      busy={formState.isSubmitting}
      onClose={onClose}
      onSubmit={submit}
    >
      {error && <Alert severity="error">{error}</Alert>}
      <Controller
        control={control}
        name="name"
        render={({ field: { ref, ...field }, fieldState }) => (
          <TextField
            {...field}
            inputRef={ref}
            label="Nome"
            autoFocus
            disabled={formState.isSubmitting}
            error={!!fieldState.error}
            helperText={fieldState.error?.message}
          />
        )}
      />
      <Controller
        control={control}
        name="targetAmount"
        render={({ field: { ref, ...field }, fieldState }) => (
          <TextField
            {...field}
            inputRef={ref}
            label="Valor-alvo (R$)"
            disabled={formState.isSubmitting}
            slotProps={{ htmlInput: { inputMode: 'decimal' } }}
            error={!!fieldState.error}
            helperText={fieldState.error?.message}
          />
        )}
      />
      <Controller
        control={control}
        name="targetDate"
        render={({ field: { ref, ...field }, fieldState }) => (
          <TextField
            {...field}
            inputRef={ref}
            label="Prazo"
            type="date"
            disabled={formState.isSubmitting}
            slotProps={{ inputLabel: { shrink: true } }}
            error={!!fieldState.error}
            helperText={fieldState.error?.message}
          />
        )}
      />
    </FormDialog>
  );
}
