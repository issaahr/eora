import { z } from 'zod';

import { decimalAmountSchema } from './manualEntrySchema';

export const savingsGoalSchema = z.object({
  name: z.string().trim().min(1, 'Informe o nome da meta.').max(100, 'Use até 100 caracteres.'),
  targetAmount: decimalAmountSchema,
  targetDate: z.iso.date({ error: 'Informe um prazo válido.' }).refine((date) => date > '0001-01-01', {
    message: 'Informe um prazo válido.',
  }),
});

export const savingsContributionSchema = z.object({ amount: decimalAmountSchema });
