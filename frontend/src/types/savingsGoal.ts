export interface SavingsGoalRequest {
  name: string;
  targetAmount: string;
  targetDate: string;
}

export interface SavingsGoal {
  id: number;
  name: string;
  targetAmountDecimal: string;
  targetDate: string;
  reservedAmountDecimal: string;
  progressPercent: number;
  remainingAmountDecimal: string;
  monthlyAmountDecimal: string | null;
  status: 'Active' | 'Reached' | 'Overdue';
  version: string;
}

export interface SavingsTransfer {
  id: number;
  description: string;
  date: string;
  amountDecimal: string;
  sourceAccountName: string;
  destinationAccountName: string;
}

export interface SavingsContribution {
  id: string;
  amountDecimal: string;
  transfer: SavingsTransfer | null;
  version: string;
  cancelledAt: string | null;
}

export interface ContributionRequest {
  amount: string;
  transferId: number | null;
}

export interface SavingsTransferPage {
  items: SavingsTransfer[];
  hasNext: boolean;
}
