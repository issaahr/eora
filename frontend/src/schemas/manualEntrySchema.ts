import { z } from 'zod';

export const manualAccountSchema = z.object({
  name: z.string().trim().min(1, 'Informe o nome da conta.').max(150, 'Use até 150 caracteres.'),
  kind: z.enum(['Unclassified', 'BankAccount', 'CreditCard']),
});

const accountId = z
  .string()
  .regex(/^[1-9]\d*$/, 'Selecione uma conta.')
  .transform(Number);

export const decimalAmountSchema = z
  .string()
  .trim()
  .regex(/^\d+([,.]\d{1,2})?$/, 'Informe o valor com até duas casas decimais.')
  .transform((value) => {
    const [whole, fraction = ''] = value.replace(',', '.').split('.');
    return `${whole.replace(/^0+(?=\d)/, '')}.${fraction.padEnd(2, '0')}`;
  })
  .refine((value) => value !== '0.00', 'Informe um valor positivo.')
  .refine((value) => value.length <= 19, 'Use até 16 algarismos antes dos centavos.');

const entrySchema = z.object({
  accountId,
  description: z.string().trim().min(1, 'Informe a descrição.').max(250, 'Use até 250 caracteres.'),
  amount: decimalAmountSchema,
  transactionDate: z.iso.date({ error: 'Informe a data da movimentação.' }),
});

const manualTransferSchema = entrySchema
  .extend({
    kind: z.literal('transfer'),
    destinationAccountId: accountId,
  })
  .refine((value) => value.accountId !== value.destinationAccountId, {
    path: ['destinationAccountId'],
    message: 'Selecione uma conta diferente da origem.',
  });

export const manualTransactionSchema = z.discriminatedUnion('kind', [
  entrySchema
    .extend({
      kind: z.literal('expense'),
      billingDueDate: z.union([z.iso.date(), z.literal('')]).optional(),
    })
    .refine((value) => !value.billingDueDate || value.billingDueDate >= value.transactionDate, {
      path: ['billingDueDate'],
      message: 'Informe um vencimento igual ou posterior à data da compra.',
    }),
  entrySchema.extend({ kind: z.literal('income') }),
  manualTransferSchema,
]);
