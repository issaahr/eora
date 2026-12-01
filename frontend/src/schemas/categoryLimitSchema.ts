import { z } from 'zod';

import { decimalAmountSchema } from './manualEntrySchema';

export const categoryLimitSchema = z.object({
  categoryId: z
    .string()
    .regex(/^[1-9]\d*$/, 'Selecione uma categoria.')
    .transform(Number),
  amount: decimalAmountSchema,
});
