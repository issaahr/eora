import { z } from 'zod';

export const manualAccountSchema = z.object({
  name: z.string().trim().min(1, 'Informe o nome da conta.').max(150, 'Use até 150 caracteres.'),
});

export const manualExpenseSchema = z.object({
  accountId: z
    .string()
    .regex(/^[1-9]\d*$/, 'Selecione uma conta.')
    .transform(Number),
  description: z.string().trim().min(1, 'Informe a descrição.').max(250, 'Use até 250 caracteres.'),
  amount: z
    .string()
    .trim()
    .regex(/^\d+([,.]\d{1,2})?$/, 'Informe o valor com até duas casas decimais.')
    .transform((value) => Number(value.replace(',', '.')))
    .refine(
      (value) => value > 0 && Number.isSafeInteger(Math.round(value * 100)),
      'Informe um valor válido e positivo.',
    ),
  transactionDate: z.iso.date({ error: 'Informe a data da movimentação.' }),
});

export type CreateManualExpense = z.output<typeof manualExpenseSchema>;
