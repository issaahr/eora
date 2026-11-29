import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, TextField } from '@mui/material';
import { isAxiosError } from 'axios';
import { useState } from 'react';
import { useForm } from 'react-hook-form';

import { createCategorySchema } from '../../schemas/categorySchema';
import { FormDialog } from '../common/FormDialog';

interface CreateCategoryDialogProps {
  onClose(): void;
  onCreate(name: string): Promise<void>;
}

export function CreateCategoryDialog({ onClose, onCreate }: CreateCategoryDialogProps) {
  const [submitError, setSubmitError] = useState('');
  const { register, handleSubmit, formState } = useForm({
    resolver: zodResolver(createCategorySchema),
    defaultValues: { name: '' },
  });
  const { ref, ...nameField } = register('name');

  const submit = handleSubmit(async ({ name }) => {
    setSubmitError('');
    try {
      await onCreate(name);
    } catch (error) {
      setSubmitError(
        isAxiosError(error) && error.response?.status === 409
          ? 'Já existe uma categoria com esse nome.'
          : 'Não foi possível criar a categoria. Tente novamente.',
      );
    }
  });

  return (
    <FormDialog
      title="Nova categoria"
      submitLabel="Criar categoria"
      busy={formState.isSubmitting}
      onSubmit={submit}
      onClose={onClose}
    >
      {submitError && <Alert severity="error">{submitError}</Alert>}
      <TextField
        label="Nome da categoria"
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
