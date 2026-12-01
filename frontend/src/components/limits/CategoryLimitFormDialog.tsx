import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, MenuItem, TextField, Typography } from '@mui/material';
import { isAxiosError } from 'axios';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';

import { categoryLimitSchema } from '../../schemas/categoryLimitSchema';
import { isStaleCategoryLimit } from '../../services/categoryLimitService';
import type { CategoryLimitUsage, CreateCategoryLimitRequest } from '../../types/categoryLimit';
import type { Category } from '../../types/history';
import { FormDialog } from '../common/FormDialog';

interface CategoryLimitFormDialogProps {
  limit?: CategoryLimitUsage;
  categories: Category[];
  onClose(): void;
  onSave(request: CreateCategoryLimitRequest): Promise<void>;
}

export function CategoryLimitFormDialog({ limit, categories, onClose, onSave }: CategoryLimitFormDialogProps) {
  const [error, setError] = useState('');
  const { control, register, formState, handleSubmit } = useForm({
    resolver: zodResolver(categoryLimitSchema),
    defaultValues: {
      categoryId: limit ? String(limit.categoryId) : '',
      amount: limit?.amountDecimal.replace('.', ',') ?? '',
    },
  });
  const { ref: amountRef, ...amountField } = register('amount');
  const submit = handleSubmit(async (request) => {
    setError('');
    try {
      await onSave(request);
    } catch (cause) {
      const status = isAxiosError(cause) ? cause.response?.status : undefined;
      if (limit && isStaleCategoryLimit(cause)) {
        setError('O teto mudou em outra sessão. Feche o formulário e confira a lista atualizada.');
      } else if (status === 409 && !limit) {
        setError('Esta categoria já tem um teto mensal.');
      } else {
        setError('Não foi possível salvar o teto mensal. Tente novamente.');
      }
    }
  });

  return (
    <FormDialog
      title={limit ? 'Editar limite' : 'Novo limite'}
      submitLabel="Salvar limite"
      busy={formState.isSubmitting}
      onSubmit={submit}
      onClose={onClose}
    >
      {error && <Alert severity="error">{error}</Alert>}
      {limit ? (
        <>
          <input type="hidden" {...register('categoryId')} />
          <Typography sx={{ overflowWrap: 'anywhere' }}>{limit.categoryName}</Typography>
        </>
      ) : (
        <Controller
          name="categoryId"
          control={control}
          render={({ field: { ref, ...field }, fieldState }) => (
            <TextField
              {...field}
              inputRef={ref}
              label="Categoria"
              select
              autoFocus
              disabled={formState.isSubmitting}
              error={!!fieldState.error}
              helperText={fieldState.error?.message}
            >
              {categories.map((category) => (
                <MenuItem
                  key={category.id}
                  value={String(category.id)}
                  sx={{ whiteSpace: 'normal', overflowWrap: 'anywhere' }}
                >
                  {category.name}
                </MenuItem>
              ))}
            </TextField>
          )}
        />
      )}
      <TextField
        {...amountField}
        inputRef={amountRef}
        label="Teto mensal (R$)"
        autoFocus={!!limit}
        disabled={formState.isSubmitting}
        slotProps={{ htmlInput: { inputMode: 'decimal' } }}
        error={!!formState.errors.amount}
        helperText={formState.errors.amount?.message ?? 'O teto se repete todos os meses.'}
      />
    </FormDialog>
  );
}
