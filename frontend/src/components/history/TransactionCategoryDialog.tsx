import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, MenuItem, TextField, Typography } from '@mui/material';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';

import { transactionCategorySchema } from '../../schemas/categorySchema';
import type { AccountTransaction, Category } from '../../types/history';
import { categoryLabel, uncategorizedLabel } from '../../types/history';
import { formatDecimalCurrency } from '../../utils/currency';
import { FormDialog } from '../common/FormDialog';

interface TransactionCategoryDialogProps {
  transaction: AccountTransaction;
  categories: Category[];
  onClose(): void;
  onSave(categoryId: number | null): Promise<void>;
}

export function TransactionCategoryDialog({
  transaction,
  categories,
  onClose,
  onSave,
}: TransactionCategoryDialogProps) {
  const [submitError, setSubmitError] = useState(false);
  const { control, formState, handleSubmit } = useForm({
    resolver: zodResolver(transactionCategorySchema),
    defaultValues: { categoryId: transaction.categoryId === null ? '' : String(transaction.categoryId) },
  });

  const submit = handleSubmit(async ({ categoryId }) => {
    setSubmitError(false);
    try {
      await onSave(categoryId === '' ? null : Number(categoryId));
    } catch {
      setSubmitError(true);
    }
  });

  return (
    <FormDialog
      title="Classificar lançamento"
      submitLabel="Salvar categoria"
      busy={formState.isSubmitting}
      onSubmit={submit}
      onClose={onClose}
    >
      {submitError && <Alert severity="error">Não foi possível salvar a categoria. Tente novamente.</Alert>}
      <Typography sx={{ overflowWrap: 'anywhere' }}>
        {transaction.description} · {formatDecimalCurrency(transaction.amountDecimal)}
      </Typography>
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
            slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }}
            error={!!fieldState.error}
            helperText={fieldState.error?.message}
          >
            <MenuItem value="">{uncategorizedLabel}</MenuItem>
            {categories.map((category) => (
              <MenuItem
                key={category.id}
                value={String(category.id)}
                sx={{ whiteSpace: 'normal', overflowWrap: 'anywhere' }}
              >
                {categoryLabel(category.name)}
              </MenuItem>
            ))}
          </TextField>
        )}
      />
    </FormDialog>
  );
}
