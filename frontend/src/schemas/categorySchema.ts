import { z } from 'zod';

export const createCategorySchema = z.object({
  name: z.string().trim().min(1, 'Informe o nome da categoria.').max(150, 'Use até 150 caracteres.'),
});

export const transactionCategorySchema = z.object({
  categoryId: z.union([z.literal(''), z.string().regex(/^[1-9]\d*$/, 'Selecione uma categoria válida.')]),
});
