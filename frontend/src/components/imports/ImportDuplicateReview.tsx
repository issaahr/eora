import { Button, Stack, Typography } from '@mui/material';

import type { ImportItem, ImportReviewRequest } from '../../types/imports';
import { formatDecimalCurrency } from '../../utils/currency';
import { importDateLabel } from '../../utils/importPresentation';

export function ImportDuplicateReview({
  item,
  disabled,
  onReview,
  onMoreMatches,
}: {
  item: ImportItem;
  disabled: boolean;
  onReview(item: ImportItem, request: ImportReviewRequest, matchLabel?: string): void;
  onMoreMatches(number: number): void;
}) {
  return (
    <Stack spacing={2}>
      {item.matches.length === 0 && (
        <Typography>
          As correspondências mudaram. Para registrar um novo lançamento, escolha Manter distinto.
        </Typography>
      )}
      {item.matches.map((match) => (
        <Stack
          key={match.id}
          sx={{
            display: 'grid',
            gap: 2,
            gridTemplateColumns: { xs: 'minmax(0,1fr)', sm: 'repeat(2, minmax(0,1fr))' },
          }}
        >
          <Stack sx={{ border: 1, borderColor: 'divider', p: 2, minWidth: 0 }}>
            <Typography variant="button">Lançamento no Livro-caixa</Typography>
            <Typography sx={{ overflowWrap: 'anywhere' }}>
              {match.description} · {formatDecimalCurrency(match.amountDecimal)}
              {match.isStricken && ' · Lançamento riscado'}
              {match.date && ` · ${importDateLabel(match.date)}`}
              {match.billingDueDateToApply &&
                ` · Ao vincular, fatura de ${importDateLabel(match.billingDueDateToApply)}`}
            </Typography>
          </Stack>
          <Stack sx={{ border: 1, borderColor: 'divider', p: 2, minWidth: 0 }}>
            <Typography variant="button">Movimento na origem</Typography>
            <Typography>
              {item.description} ·{' '}
              {item.currency === 'BRL'
                ? formatDecimalCurrency(item.amountDecimal)
                : `${item.amountDecimal} ${item.currency}`}
            </Typography>
          </Stack>
          <Button
            sx={{ gridColumn: '1 / -1', justifySelf: 'start' }}
            variant="contained"
            disabled={disabled}
            onClick={() =>
              onReview(
                item,
                { decision: 'MatchExisting', transactionId: match.id },
                match.isStricken ? match.description + ' (riscado)' : match.description,
              )
            }
          >
            Confirmar correspondência
          </Button>
        </Stack>
      ))}
      {item.hasMoreMatches && (
        <Button disabled={disabled} onClick={() => onMoreMatches(item.number)}>
          Carregar mais correspondências
        </Button>
      )}
      <Button
        variant="outlined"
        sx={{ alignSelf: 'start' }}
        disabled={disabled}
        onClick={() => onReview(item, { decision: 'KeepSeparate' })}
      >
        Manter lançamento distinto
      </Button>
    </Stack>
  );
}
