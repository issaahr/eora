import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, MenuItem, TextField } from '@mui/material';
import { useState } from 'react';
import { useForm } from 'react-hook-form';

import { manualAccountSchema } from '../../schemas/manualEntrySchema';
import type { AccountKind } from '../../types/history';
import { FormDialog } from '../common/FormDialog';

interface ManualAccountDialogProps {
  onClose(): void;
  onCreate(name: string, kind: AccountKind): Promise<void>;
}

export function ManualAccountDialog({ onClose, onCreate }: ManualAccountDialogProps) {
  const [submitError, setSubmitError] = useState(false);
  const { register, handleSubmit, formState } = useForm<{ name: string; kind: AccountKind }>({
    resolver: zodResolver(manualAccountSchema),
    defaultValues: { name: '', kind: 'Unclassified' },
  });
  const { ref, ...nameField } = register('name');

  const submit = handleSubmit(async ({ name, kind }) => {
    setSubmitError(false);
    try {
      await onCreate(name, kind);
    } catch {
      setSubmitError(true);
    }
  });

  return (
    <FormDialog
      title="Nova conta manual"
      submitLabel="Criar conta"
      busy={formState.isSubmitting}
      onSubmit={submit}
      onClose={onClose}
    >
      {submitError && <Alert severity="error">Não foi possível cadastrar a conta. Tente novamente.</Alert>}
      <TextField
        label="Nome da conta"
        autoFocus
        disabled={formState.isSubmitting}
        {...nameField}
        inputRef={ref}
        error={!!formState.errors.name}
        helperText={formState.errors.name?.message}
      />
      <TextField
        label="Tipo de conta"
        select
        defaultValue="Unclassified"
        disabled={formState.isSubmitting}
        {...register('kind')}
      >
        <MenuItem value="Unclassified">Conta manual</MenuItem>
        <MenuItem value="BankAccount">Conta bancária</MenuItem>
        <MenuItem value="CreditCard">Cartão de crédito</MenuItem>
      </TextField>
    </FormDialog>
  );
}
