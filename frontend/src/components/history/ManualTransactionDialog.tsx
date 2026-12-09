import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Box,
  LinearProgress,
  MenuItem,
  Stack,
  TextField,
  ToggleButton,
  ToggleButtonGroup,
  Typography,
} from '@mui/material';
import { useState } from 'react';
import { Controller, useForm, useWatch } from 'react-hook-form';
import type { z } from 'zod';

import { manualTransactionSchema } from '../../schemas/manualEntrySchema';
import { readApiFailure } from '../../services/apiFailure';
import type {
  Account,
  AccountTransaction,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
} from '../../types/history';
import { manualKindByType, manualTransactionLabels } from '../../types/history';
import { FormDialog } from '../common/FormDialog';

interface ManualTransactionDialogProps {
  accounts: Account[];
  defaultAccountId: number | null;
  defaultDate: string;
  transaction: AccountTransaction | null;
  conflict?: string;
  onSave(kind: ManualTransactionKind, entry: ManualTransactionRequest | ManualTransferRequest): Promise<void>;
  onClose(): void;
}

export function ManualTransactionDialog({
  accounts,
  defaultAccountId,
  defaultDate,
  transaction,
  conflict,
  onSave,
  onClose,
}: ManualTransactionDialogProps) {
  const [submitError, setSubmitError] = useState('');
  const { control, getFieldState, register, handleSubmit, clearErrors, setValue, formState } = useForm<
    z.input<typeof manualTransactionSchema>,
    unknown,
    z.output<typeof manualTransactionSchema>
  >({
    resolver: zodResolver(
      manualTransactionSchema.superRefine((entry, context) => {
        if (
          transaction?.isImported &&
          !transaction.billingDueDate &&
          !transaction.reviewedBillingMonth &&
          transaction.billingForecastMonth &&
          entry.transactionDate.slice(0, 7) > transaction.billingForecastMonth.slice(0, 7)
        ) {
          context.addIssue({
            code: 'custom',
            path: ['transactionDate'],
            message: 'Revise o mês da fatura antes de mover a compra para depois da previsão.',
          });
        }
        if (
          transaction?.isImported &&
          ((transaction.billingDueDate && entry.transactionDate > transaction.billingDueDate) ||
            (transaction.reviewedBillingMonth &&
              entry.transactionDate.slice(0, 7) > transaction.reviewedBillingMonth.slice(0, 7)))
        ) {
          context.addIssue({
            code: 'custom',
            path: ['transactionDate'],
            message: 'Confira a data da compra e o mês da fatura.',
          });
        }
      }),
    ),
    defaultValues: {
      kind: transaction ? manualKindByType[transaction.type] : 'expense',
      accountId: String(transaction?.accountId ?? defaultAccountId ?? ''),
      destinationAccountId: String(transaction?.destinationAccountId ?? ''),
      description: transaction?.description ?? '',
      amount: transaction?.amountDecimal.replace('.', ',') ?? '',
      transactionDate: transaction?.transactionDate ?? defaultDate,
      billingDueDate: transaction?.isImported ? '' : (transaction?.billingDueDate ?? ''),
    },
  });
  const { errors, isSubmitting } = formState;
  const destinationError = getFieldState('destinationAccountId', formState).error;
  const { ref: descriptionRef, ...descriptionField } = register('description');
  const { ref: dateRef, ...dateField } = register('transactionDate');
  const { ref: amountRef, ...amountField } = register('amount');
  const { ref: dueRef, ...dueField } = register('billingDueDate');
  const dueError = getFieldState('billingDueDate', formState).error;

  const kind = useWatch({ control, name: 'kind' });
  const selectedAccount = useWatch({ control, name: 'accountId' });
  const isCardExpense =
    kind === 'expense' &&
    accounts.some((account) => String(account.id) === selectedAccount && account.kind === 'CreditCard');
  const isTransfer = kind === 'transfer';
  const label = manualTransactionLabels[kind];
  const needsAccounts = accounts.length < (isTransfer ? 2 : 1);

  const submit = handleSubmit(async (payload) => {
    setSubmitError('');
    try {
      const { accountId, description, amount, transactionDate } = payload;
      const entry = {
        accountId,
        description,
        amount,
        transactionDate,
        ...(isCardExpense &&
          payload.kind === 'expense' &&
          payload.billingDueDate && {
            billingDueDate: payload.billingDueDate,
          }),
        ...(isCardExpense &&
          payload.kind === 'expense' &&
          transaction?.billingDueDate &&
          !payload.billingDueDate && { clearBillingDueDate: true }),
      };
      await onSave(
        payload.kind,
        payload.kind === 'transfer' ? { ...entry, destinationAccountId: payload.destinationAccountId } : entry,
      );
    } catch (error) {
      setSubmitError(
        !transaction && readApiFailure(error).status === 409
          ? 'Confira o histórico antes de tentar criar este lançamento novamente.'
          : 'Não foi possível salvar o lançamento. Tente novamente.',
      );
    }
  });

  return (
    <FormDialog
      title={transaction ? 'Editar ' + label : 'Novo lançamento'}
      submitLabel={
        isSubmitting
          ? 'Salvando…'
          : submitError
            ? 'Tentar de novo'
            : transaction
              ? 'Salvar alterações'
              : 'Lançar ' + label
      }
      busy={isSubmitting}
      submitDisabled={needsAccounts || Boolean(conflict)}
      onSubmit={submit}
      onClose={onClose}
    >
      {isSubmitting && (
        <Stack role="status" spacing={2}>
          <Typography>Salvando o lançamento…</Typography>
          <LinearProgress color="inherit" />
        </Stack>
      )}
      {submitError && <Alert severity="error">{submitError}</Alert>}
      <Stack spacing={3} sx={{ display: isSubmitting ? 'none' : 'flex' }}>
        {!transaction && (
          <Box>
            <Typography variant="button" component="div">
              Tipo de lançamento
            </Typography>
            <ToggleButtonGroup
              aria-label="Tipo de lançamento"
              value={kind}
              exclusive
              fullWidth
              size="small"
              disabled={isSubmitting}
              onChange={(_, value: ManualTransactionKind | null) => {
                if (value) {
                  setValue('kind', value);
                  clearErrors();
                }
              }}
              sx={{ '& .MuiToggleButton-root': { px: 2 } }}
            >
              <ToggleButton value="expense">Despesa</ToggleButton>
              <ToggleButton value="income">Receita</ToggleButton>
              <ToggleButton value="transfer">Transferência</ToggleButton>
            </ToggleButtonGroup>
          </Box>
        )}
        {needsAccounts && (
          <Alert severity="info">
            {isTransfer
              ? 'Cadastre duas contas para lançar uma transferência.'
              : 'Crie uma conta manual para registrar um lançamento.'}
          </Alert>
        )}
        {conflict && (
          <Alert severity="warning">{conflict} Feche e reabra este lançamento para editar a versão atual.</Alert>
        )}
        <Controller
          name="accountId"
          control={control}
          render={({ field: { ref, ...field } }) => (
            <TextField
              {...field}
              onChange={(event) => {
                field.onChange(event);
                setValue('billingDueDate', '');
                clearErrors('billingDueDate');
              }}
              inputRef={ref}
              select
              label={isTransfer ? 'Conta de origem' : 'Conta'}
              disabled={needsAccounts || isSubmitting || transaction?.isImported}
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
                disabled={needsAccounts || isSubmitting || transaction?.isImported}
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
          autoFocus={transaction !== null}
          disabled={isSubmitting}
          {...descriptionField}
          inputRef={descriptionRef}
          error={!!errors.description}
          helperText={errors.description?.message}
        />
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
          <TextField
            label="Data da movimentação"
            type="date"
            disabled={isSubmitting}
            slotProps={{ inputLabel: { shrink: true } }}
            {...dateField}
            inputRef={dateRef}
            error={!!errors.transactionDate}
            helperText={errors.transactionDate?.message}
            fullWidth
          />
          <TextField
            label="Valor (R$)"
            disabled={isSubmitting}
            slotProps={{ htmlInput: { inputMode: 'decimal', readOnly: transaction?.isBankLinked } }}
            {...amountField}
            inputRef={amountRef}
            error={!!errors.amount}
            helperText={
              errors.amount?.message ?? (transaction?.isBankLinked ? 'Valor informado pelo banco.' : undefined)
            }
            fullWidth
          />
        </Stack>
        {isCardExpense && !transaction?.isImported && (
          <TextField
            label="Vencimento da fatura"
            type="date"
            disabled={isSubmitting}
            slotProps={{ inputLabel: { shrink: true } }}
            {...dueField}
            inputRef={dueRef}
            error={!!dueError}
            helperText={dueError?.message ?? 'Deixe em branco se o vencimento ainda não estiver confirmado.'}
          />
        )}
      </Stack>
    </FormDialog>
  );
}
