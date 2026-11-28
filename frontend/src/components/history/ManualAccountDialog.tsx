import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, TextField } from '@mui/material';
import { useState } from 'react';
import { useForm } from 'react-hook-form';

import { manualAccountSchema } from '../../schemas/manualEntrySchema';
import { FormDialog } from '../common/FormDialog';

interface ManualAccountDialogProps {
  onClose(): void;
  onCreate(name: string): Promise<void>;
}

export function ManualAccountDialog({ onClose, onCreate }: ManualAccountDialogProps) {
  const [submitError, setSubmitError] = useState(false);
  const { register, handleSubmit, formState } = useForm({
    resolver: zodResolver(manualAccountSchema),
    defaultValues: { name: '' },
  });
  const { ref, ...nameField } = register('name');

  const submit = handleSubmit(async ({ name }) => {
    setSubmitError(false);
    try {
      await onCreate(name);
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
    </FormDialog>
  );
}
