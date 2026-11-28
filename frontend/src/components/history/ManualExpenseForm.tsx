import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { type ReactNode, useEffect, useRef, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import type { z } from 'zod';

import { manualExpenseSchema } from '../../schemas/manualEntrySchema';
import type { Account, AccountTransaction, ManualExpenseRequest } from '../../types/history';

interface ManualExpenseFormProps {
  accounts: Account[];
  defaultAccountId: number | null;
  defaultDate: string;
  transaction: AccountTransaction | null;
  disabled: boolean;
  children: ReactNode;
  onSave(expense: ManualExpenseRequest): Promise<void>;
  onCancel(): void;
}

export function ManualExpenseForm({
  accounts,
  defaultAccountId,
  defaultDate,
  transaction,
  disabled,
  children,
  onSave,
  onCancel,
}: ManualExpenseFormProps) {
  const [submitError, setSubmitError] = useState(false);
  const heading = useRef<HTMLHeadingElement>(null);
  const { control, register, handleSubmit, reset, setValue, formState } = useForm<
    z.input<typeof manualExpenseSchema>,
    unknown,
    ManualExpenseRequest
  >({
    resolver: zodResolver(manualExpenseSchema),
    defaultValues: {
      accountId: String(transaction?.accountId ?? defaultAccountId ?? ''),
      description: transaction?.description ?? '',
      amount: transaction?.amountDecimal.replace('.', ',') ?? '',
      transactionDate: transaction?.transactionDate ?? defaultDate,
    },
  });
  const { errors, isSubmitting } = formState;

  useEffect(() => {
    if (transaction) {
      heading.current?.focus();
    } else if (defaultAccountId !== null) {
      setValue('accountId', String(defaultAccountId), { shouldValidate: true });
    }
  }, [defaultAccountId, setValue, transaction]);

  const submit = handleSubmit(async (expense) => {
    setSubmitError(false);
    try {
      await onSave(expense);
      if (!transaction) {
        reset({
          accountId: String(expense.accountId),
          description: '',
          amount: '',
          transactionDate: expense.transactionDate,
        });
      }
    } catch {
      setSubmitError(true);
    }
  });

  return (
    <Stack component="form" aria-labelledby="expense-heading" spacing={2} onSubmit={submit} noValidate>
      <Typography variant="h6" component="h2" id="expense-heading" tabIndex={-1} ref={heading}>
        {transaction ? 'Editar despesa' : 'Nova despesa'}
      </Typography>
      {children}
      {submitError && <Alert severity="error">Não foi possível salvar a despesa. Tente novamente.</Alert>}
      <Controller
        name="accountId"
        control={control}
        render={({ field: { ref, ...field } }) => (
          <TextField
            {...field}
            inputRef={ref}
            select
            label="Conta"
            disabled={disabled || isSubmitting}
            error={!!errors.accountId}
            helperText={errors.accountId?.message}
          >
            <MenuItem value="">Selecione uma conta</MenuItem>
            {accounts.map((account) => (
              <MenuItem key={account.id} value={String(account.id)}>
                {account.name}
              </MenuItem>
            ))}
          </TextField>
        )}
      />
      <TextField
        label="Descrição"
        {...register('description')}
        error={!!errors.description}
        helperText={errors.description?.message}
      />
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
        <TextField
          label="Data da movimentação"
          type="date"
          slotProps={{ inputLabel: { shrink: true } }}
          {...register('transactionDate')}
          error={!!errors.transactionDate}
          helperText={errors.transactionDate?.message}
          fullWidth
        />
        <TextField
          label="Valor (R$)"
          slotProps={{ htmlInput: { inputMode: 'decimal' } }}
          {...register('amount')}
          error={!!errors.amount}
          helperText={errors.amount?.message}
          fullWidth
        />
      </Stack>
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
        {transaction && (
          <Button type="button" onClick={onCancel} disabled={isSubmitting}>
            Cancelar edição
          </Button>
        )}
        <Button type="submit" variant="contained" disabled={disabled || isSubmitting}>
          {transaction ? 'Salvar alterações' : 'Lançar despesa'}
        </Button>
      </Stack>
    </Stack>
  );
}
