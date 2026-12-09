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

export type BankSyncStatus = {
  sourceId: string;
  canReconnect: boolean;
  status:
    | 'Pending'
    | 'Ready'
    | 'Failed'
    | 'ReauthorizationRequired'
    | 'IdentificationRequired'
    | 'Disconnected'
    | 'InactiveProfile'
    | 'AwaitingReconciliation';
  lastSuccessAt: string | null;
  nextAttemptAt: string;
  bankName?: string | null;
  institutionDeclared?: boolean | null;
  sandbox?: boolean;
};

export type BankAccountAlias = {
  currentAccount: string;
  originalAccount: string;
  movements?: Record<string, string>;
  window?: { outsideWindow: string[]; newMovements: string[] };
};
export type PersonalBankLink = {
  mappings?: BankAccountAlias[];
  itemId: string;
  institutionCode?: string;
  sourceId?: string;
};

export type BankConnectSession = {
  attemptId: string;
  token: string;
  itemId: string | null;
  connectorIds: number[];
  sandbox: boolean;
  expiresAt: string;
};

export type ImportStatus =
  | 'Pending'
  | 'Imported'
  | 'ReviewedOutsideLedger'
  | 'AlreadyImported'
  | 'Provisional'
  | 'NeedsReview'
  | 'PossibleDuplicate'
  | 'Invalid'
  | 'Failed';

export type ImportItemReason =
  | 'SourceMovementChanged'
  | 'LedgerEntryRemoved'
  | 'PossibleDuplicate'
  | 'BillCoverageIncomplete'
  | 'ProcessingFailed'
  | 'BillPaymentConflict'
  | 'SourceChangeDismissed'
  | 'SourceChangeSuperseded';

export type IngestionIssueCode =
  | 'InvalidSourceReference'
  | 'InvalidExternalReference'
  | 'InvalidMovementDate'
  | 'InvalidDescription'
  | 'InvalidDirection'
  | 'InvalidAmount'
  | 'InvalidCurrency'
  | 'InvalidSettlementStatus'
  | 'InvalidOperationHint'
  | 'InvalidCardDetails'
  | 'InvalidBillingDetails'
  | 'InvalidInstallments'
  | 'SourceUnavailable'
  | 'UnlinkedAccount'
  | 'LedgerCurrencyUnavailable'
  | 'UnknownBillingMonth'
  | 'BillPaymentNeedsReconciliation'
  | 'UnclassifiedAccount'
  | 'MissingCardDetails'
  | 'AccountKindMismatch'
  | 'InvalidSuggestedCategory'
  | 'InvalidBillPaymentEvidence'
  | 'CardAdjustmentNeedsReconciliation';

export type ImportMatch = {
  id: number;
  description: string;
  amountDecimal: string;
  date: string | null;
  billingDueDateToApply: string | null;
  isStricken?: boolean;
};

export type ImportMatchPage = { matches: ImportMatch[]; hasNext: boolean };

type ImportFinancialValues = {
  description?: string | null;
  amountDecimal: string;
  date: string | null;
  billingDueDate: string | null;
  reviewedBillingMonth?: string | null;
  billingForecastMonth?: string | null;
};

export type ImportSourceChange = {
  version: number;
  current: ImportFinancialValues;
  proposed: ImportFinancialValues;
};

export type CardMonthReview = { month: string | null; purchaseDate: string; version: number | null };
export type BillingForecastEvidence = 'ProviderForecast' | 'StatementPostingDate' | 'MovementDate';

export type ReviewCardMonthRequest = { month: string; version?: number | null };
export type ReviewCardMonthBatchRequest = { month: string; items: { number: number; version: number | null }[] };

export type CardOperationDecision =
  'Purchase' | 'RecordBillPayment' | 'CreditCashback' | 'RecordReversal' | 'RecordAdjustment';

export type ImportItem = {
  operationChoices?: CardOperationDecision[];
  reviewedOperation?: CardOperationDecision;
  monthIssue?: 'ConflictingDates' | 'UnresolvedBill' | 'HistoricalCycleUnavailable' | null;
  currentReviewBatch?: string | null;
  sourceStatementMonth?: string;
  canConfirmBillingDate: boolean;
  number: number;
  description: string;
  amountDecimal: string;
  currency: string;
  date: string;
  forecastBillingMonth: string | null;
  status: ImportStatus;
  reason: ImportItemReason | null;
  issues: { field: string; code: IngestionIssueCode }[];
  matches: ImportMatch[];
  hasMoreMatches?: boolean;
  sourceChange?: ImportSourceChange | null;
  billingMonthReview?: CardMonthReview | null;
  billingForecastEvidence?: BillingForecastEvidence | null;
};

export type ImportBatchDetail = {
  batch: ImportBatch;
  items: ImportItem[];
  refresh?: { reobserved: number; missingItems: number[] } | null;
};

export type ImportReviewRequest =
  { decision: 'MatchExisting'; transactionId: number } | { decision: 'KeepSeparate'; transactionId?: never };
export type SpreadsheetAccountKind = 'BankAccount' | 'CreditCard';
export type SpreadsheetMappingMode = 'SingleAccount' | 'AccountColumn';

export interface SpreadsheetAccountMapping {
  label?: string;
  accountId: number;
  kind: SpreadsheetAccountKind;
}

export interface SpreadsheetMapping {
  mode: SpreadsheetMappingMode;
  accounts: SpreadsheetAccountMapping[];
}

export interface SpreadsheetInspection {
  sheets: string[];
  sheet: string | null;
  hasAccountColumn: boolean;
  accountLabels: string[];
  rowCount: number;
}

export interface SpreadsheetRowPreview {
  number: number;
  cells: Record<string, string>;
  errors: Record<string, string>;
  amountDecimal: string | null;
  accountName: string | null;
  warning: string | null;
}

export interface SpreadsheetPreview {
  rows: SpreadsheetRowPreview[];
  acceptedCount: number;
  previewToken: string | null;
  incomplete: boolean;
}
