import type { SavingsTransfer } from '../types/savingsGoal';
import { formatDecimalCurrency } from './currency';

export function savingsTransferLabel(transfer: SavingsTransfer) {
  const date = transfer.date.split('-').reverse().join('/');
  const amount = formatDecimalCurrency(transfer.amountDecimal);
  return `${transfer.description} · ${transfer.sourceAccountName} → ${transfer.destinationAccountName} · ${date} · ${amount} · #${transfer.id}`;
}
