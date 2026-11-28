import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, Stack, TextField, Typography } from '@mui/material';
import { useState } from 'react';
import { useForm } from 'react-hook-form';

import { manualAccountSchema } from '../../schemas/manualEntrySchema';

interface ManualAccountFormProps {
  disabled: boolean;
  onCreate(name: string): Promise<void>;
}

export function ManualAccountForm({ disabled, onCreate }: ManualAccountFormProps) {
  const [submitError, setSubmitError] = useState(false);
  const { register, handleSubmit, reset, formState } = useForm({
    resolver: zodResolver(manualAccountSchema),
    defaultValues: { name: '' },
  });

  const submit = handleSubmit(async ({ name }) => {
    setSubmitError(false);
    try {
      await onCreate(name);
      reset();
    } catch {
      setSubmitError(true);
    }
  });

  return (
    <Stack component="form" aria-label="Nova conta manual" spacing={2} onSubmit={submit} noValidate>
      <Typography variant="h6" component="h2">
        Nova conta manual
      </Typography>
      {submitError && <Alert severity="error">Não foi possível cadastrar a conta. Tente novamente.</Alert>}
      <TextField
        label="Nome da conta"
        {...register('name')}
        error={!!formState.errors.name}
        helperText={formState.errors.name?.message}
      />
      <Button type="submit" variant="outlined" disabled={disabled || formState.isSubmitting}>
        Criar conta
      </Button>
    </Stack>
  );
}
