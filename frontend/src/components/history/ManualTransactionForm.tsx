import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { type ReactNode, useEffect, useRef, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import type { z } from 'zod';

import { manualTransactionSchema } from '../../schemas/manualEntrySchema';
import type {
  Account,
  AccountTransaction,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
} from '../../types/history';
import { manualTransactionLabels } from '../../types/history';

interface ManualTransactionFormProps {
  kind: ManualTransactionKind;
  accounts: Account[];
  defaultAccountId: number | null;
  defaultDate: string;
  transaction: AccountTransaction | null;
  disabled: boolean;
  children: ReactNode;
  onSave(entry: ManualTransactionRequest | ManualTransferRequest): Promise<void>;
  onCancel(): void;
}

export function ManualTransactionForm({
  kind,
  accounts,
  defaultAccountId,
  defaultDate,
  transaction,
  disabled,
  children,
  onSave,
  onCancel,
}: ManualTransactionFormProps) {
  const isTransfer = kind === 'transfer';
  const label = manualTransactionLabels[kind];
  const title = transaction ? 'Editar ' + label : 'Nova ' + label;
  const [submitError, setSubmitError] = useState(false);
  const heading = useRef<HTMLHeadingElement>(null);
  const { control, getFieldState, getValues, register, handleSubmit, reset, setValue, formState } = useForm<
    z.input<typeof manualTransactionSchema>,
    unknown,
    z.output<typeof manualTransactionSchema>
  >({
    resolver: zodResolver(manualTransactionSchema),
    defaultValues: {
      kind,
      accountId: String(transaction?.accountId ?? defaultAccountId ?? ''),
      ...(isTransfer ? { destinationAccountId: String(transaction?.destinationAccountId ?? '') } : {}),
      description: transaction?.description ?? '',
      amount: transaction?.amountDecimal.replace('.', ',') ?? '',
      transactionDate: transaction?.transactionDate ?? defaultDate,
    },
  });
  const { errors, isSubmitting } = formState;
  const destinationError = getFieldState('destinationAccountId', formState).error;

  useEffect(() => {
    if (transaction) {
      heading.current?.focus();
    } else if (defaultAccountId !== null) {
      setValue('accountId', String(defaultAccountId), { shouldValidate: true });
    }
  }, [defaultAccountId, setValue, transaction]);

  const submit = handleSubmit(async (payload) => {
    setSubmitError(false);
    try {
      const { accountId, description, amount, transactionDate } = payload;
      const entry = { accountId, description, amount, transactionDate };
      await onSave(
        payload.kind === 'transfer' ? { ...entry, destinationAccountId: payload.destinationAccountId } : entry,
      );
      if (!transaction) {
        reset({ ...getValues(), description: '', amount: '' });
      }
    } catch {
      setSubmitError(true);
    }
  });

  return (
    <Stack component="form" aria-labelledby="transaction-heading" spacing={2} onSubmit={submit} noValidate>
      <Typography variant="h6" component="h2" id="transaction-heading" tabIndex={-1} ref={heading}>
        {title}
      </Typography>
      {children}
      {submitError && <Alert severity="error">Não foi possível salvar o lançamento. Tente novamente.</Alert>}
      <Controller
        name="accountId"
        control={control}
        render={({ field: { ref, ...field } }) => (
          <TextField
            {...field}
            inputRef={ref}
            select
            label={isTransfer ? 'Conta de origem' : 'Conta'}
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
      {isTransfer && (
        <Controller
          name="destinationAccountId"
          control={control}
          render={({ field: { ref, ...field } }) => (
            <TextField
              {...field}
              inputRef={ref}
              select
              label="Conta de destino"
              disabled={disabled || isSubmitting}
              error={!!destinationError}
              helperText={destinationError?.message}
            >
              <MenuItem value="">Selecione uma conta de destino</MenuItem>
              {accounts.map((account) => (
                <MenuItem key={account.id} value={String(account.id)}>
                  {account.name}
                </MenuItem>
              ))}
            </TextField>
          )}
        />
      )}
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
          {transaction ? 'Salvar alterações' : 'Lançar ' + label}
        </Button>
      </Stack>
    </Stack>
  );
}
