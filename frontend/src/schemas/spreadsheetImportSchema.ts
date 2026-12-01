import { z } from 'zod';

const maxFileBytes = 60 * 1024;

export const spreadsheetFileSchema = z
  .file({ error: 'Selecione um arquivo CSV ou XLSX.' })
  .min(1, 'O arquivo está vazio.')
  .max(maxFileBytes, `O arquivo deve ter até ${maxFileBytes / 1024} KiB.`)
  .refine((file) => /\.(csv|xlsx)$/i.test(file.name), 'Selecione um arquivo CSV ou XLSX.');

export const spreadsheetMappingSchema = z
  .object({
    mode: z.enum(['SingleAccount', 'AccountColumn']),
    accounts: z.array(
      z.object({
        label: z.string().min(1).optional(),
        accountId: z.number().int().positive({ error: 'Escolha a conta de destino.' }),
        kind: z.enum(['BankAccount', 'CreditCard'], { error: 'Escolha o tipo de cada conta de destino.' }),
      }),
    ),
  })
  .refine(({ mode, accounts }) => mode !== 'SingleAccount' || accounts.length === 1, {
    error: 'Escolha a conta de destino.',
  })
  .refine(
    ({ accounts }) => {
      const kinds = new Map<number, string>();
      for (const account of accounts) {
        if (kinds.has(account.accountId) && kinds.get(account.accountId) !== account.kind) return false;
        kinds.set(account.accountId, account.kind);
      }
      return true;
    },
    { error: 'Escolha um único tipo para cada conta de destino.' },
  );
