export type ImportBatch = {
  id: string;
  createdAt: string;
  lastAttemptAt: string | null;
  itemCount: number;
  appliedCount: number;
  pendingCount: number;
  reviewCount: number;
  failureCount: number;
};

export type ImportBatchPage = { page: number; items: ImportBatch[]; hasNext: boolean };

export type ImportStatus =
  | 'Pending'
  | 'Imported'
  | 'AlreadyImported'
  | 'Provisional'
  | 'NeedsReview'
  | 'PossibleDuplicate'
  | 'Invalid'
  | 'Failed';

export type ImportMatch = {
  id: number;
  description: string;
  amountDecimal: string;
  date: string | null;
  billingDueDateToApply: string | null;
};

export type ImportItem = {
  number: number;
  description: string;
  amountDecimal: string;
  currency: string;
  date: string;
  forecastBillingMonth: string | null;
  status: ImportStatus;
  reason: string | null;
  issues: { field: string; code: string }[];
  matches: ImportMatch[];
};

export type ImportBatchDetail = { batch: ImportBatch; items: ImportItem[] };

export type ImportReviewRequest =
  { decision: 'MatchExisting'; transactionId: number } | { decision: 'KeepSeparate'; transactionId?: never };
