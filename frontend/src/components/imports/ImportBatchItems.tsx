import { Stack, Typography } from '@mui/material';

import { eoraTokens } from '../../theme/eoraTokens';
import type {
  CardOperationDecision,
  ImportItem,
  ImportReviewRequest,
  ReviewCardMonthBatchRequest,
  ReviewCardMonthRequest,
} from '../../types/imports';
import { FramedPanel } from '../common/FramedPanel';
import { BillingDateForm, BillingMonthGroupActions, BillingMonthReview } from './ImportBillingReview';
import { ImportDuplicateReview } from './ImportDuplicateReview';
import { ImportItemHeading, ImportItemMessages } from './ImportItemDetails';
import { ImportOperationReview } from './ImportOperationReview';
import { SourceChangeActions } from './ImportSourceChangeActions';

export function ImportBatchItems({
  items,
  disabled,
  onReview,
  onConfirmBillingDate,
  onReviewOperation,
  onOpenBatch,
  onMoreMatches,
  onReviewBillingMonth,
  onReviewBillingMonths,
  onResolveSourceChange,
}: {
  items: ImportItem[];
  disabled: boolean;
  onResolveSourceChange: (number: number, acceptUpdate: boolean, version: number) => void;
  onReview: (item: ImportItem, request: ImportReviewRequest, matchLabel?: string) => void;
  onMoreMatches: (number: number) => void;
  onOpenBatch: (id: string) => void;
  onReviewOperation: (number: number, decision: CardOperationDecision) => Promise<boolean>;
  onConfirmBillingDate: (number: number, billingDueDate: string) => void;
  onReviewBillingMonth: (number: number, request: ReviewCardMonthRequest) => Promise<boolean>;
  onReviewBillingMonths: (request: ReviewCardMonthBatchRequest) => Promise<boolean>;
}) {
  const isCompleted = ({ status }: ImportItem) =>
    status === 'Imported' || status === 'AlreadyImported' || status === 'ReviewedOutsideLedger';
  const ordered = [...items].sort((first, second) => first.number - second.number);
  return (
    <FramedPanel labelledBy="batch-movements">
      <Stack spacing={3}>
        <Typography
          id="batch-movements"
          component="h2"
          variant="button"
          sx={{ pb: 2, borderBottom: eoraTokens.summary.panelRule }}
        >
          Movimentos do lote
        </Typography>
        {items.length === 0 && <Typography role="status">Nenhum movimento neste lote.</Typography>}
        {items.length > 0 && items.every(isCompleted) && (
          <Typography role="status">Nenhuma pendência neste lote.</Typography>
        )}
        <BillingMonthGroupActions items={items} disabled={disabled} onSave={onReviewBillingMonths} />
        <Stack
          component="ul"
          sx={{ listStyle: 'none', p: 0, m: 0, '& > li + li': { borderTop: 1, borderColor: 'divider' } }}
        >
          {ordered.map((item) => (
            <Stack component="li" key={item.number} spacing={2} sx={{ py: 3, minWidth: 0 }}>
              <ImportItemHeading item={item} />
              {item.billingMonthReview && (
                <BillingMonthReview
                  option={item.billingMonthReview}
                  disabled={disabled}
                  onSave={(request) => onReviewBillingMonth(item.number, request)}
                />
              )}
              <ImportItemMessages item={item} onOpenBatch={onOpenBatch} />
              <ImportOperationReview item={item} disabled={disabled} onReview={onReviewOperation} />
              {item.canConfirmBillingDate &&
                !item.reason &&
                item.issues.some(({ code }) => code === 'UnknownBillingMonth') && (
                  <BillingDateForm item={item} disabled={disabled} onConfirm={onConfirmBillingDate} />
                )}
              {item.sourceChange && (
                <SourceChangeActions
                  change={item.sourceChange}
                  disabled={disabled}
                  onResolve={(accept, version) => onResolveSourceChange(item.number, accept, version)}
                />
              )}
              {item.status === 'PossibleDuplicate' && (
                <ImportDuplicateReview
                  item={item}
                  disabled={disabled}
                  onReview={onReview}
                  onMoreMatches={onMoreMatches}
                />
              )}
            </Stack>
          ))}
        </Stack>
      </Stack>
    </FramedPanel>
  );
}
