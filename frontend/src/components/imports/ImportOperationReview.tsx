import { Button, Stack, Typography } from '@mui/material';

import type { CardOperationDecision, ImportItem } from '../../types/imports';
import { importLabel } from '../../utils/importPresentation';

const operationLabels: Record<CardOperationDecision, string> = {
  Purchase: 'Compra no cartão',
  CreditCashback: 'Cashback como receita',
  RecordBillPayment: 'Pagamento de fatura fora do consolidado',
  RecordReversal: 'Estorno fora do consolidado',
  RecordAdjustment: 'Ajuste fora do consolidado',
};

export function ImportOperationReview({
  item,
  disabled,
  onReview,
}: {
  item: ImportItem;
  disabled: boolean;
  onReview(number: number, decision: CardOperationDecision): Promise<boolean>;
}) {
  return (
    <>
      {item.reviewedOperation && (
        <Typography>
          Decisão registrada · {importLabel(operationLabels, item.reviewedOperation, 'Natureza revisada')}
        </Typography>
      )}
      {item.operationChoices?.length ? (
        <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap' }}>
          {item.operationChoices
            .filter((decision) => Object.prototype.hasOwnProperty.call(operationLabels, decision))
            .map((decision) => (
              <Button key={decision} disabled={disabled} onClick={() => void onReview(item.number, decision)}>
                {operationLabels[decision]}
              </Button>
            ))}
        </Stack>
      ) : null}
    </>
  );
}
