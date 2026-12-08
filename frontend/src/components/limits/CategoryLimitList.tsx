import {
  Box,
  Button,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';

import { eoraTokens } from '../../theme/eoraTokens';
import type { CategoryLimitUsage } from '../../types/categoryLimit';
import { formatDecimalCurrency } from '../../utils/currency';
import { LimitConsumption } from './LimitConsumption';

const columns = [
  { field: 'amountDecimal', label: 'Teto mensal' },
  { field: 'spentDecimal', label: 'Gasto' },
] as const;

interface LimitActionsProps {
  disabled: boolean;
  limit: CategoryLimitUsage;
  onEdit(limit: CategoryLimitUsage): void;
  onRemove(limit: CategoryLimitUsage): void;
}

function LimitActions({ disabled, limit, onEdit, onRemove }: LimitActionsProps) {
  const name = limit.categoryName;
  return (
    <Stack direction="row" sx={{ flexWrap: 'wrap', justifyContent: { xs: 'start', md: 'end' }, gap: 1 }}>
      <Button
        variant="outlined"
        disabled={disabled}
        aria-label={`Editar limite de ${name}`}
        onClick={() => onEdit(limit)}
      >
        ✎
      </Button>
      <Button
        disabled={disabled}
        variant="outlined"
        aria-label={`Excluir limite de ${name}`}
        onClick={() => onRemove(limit)}
      >
        ×
      </Button>
    </Stack>
  );
}

function LimitAmount({ value }: { value: string }) {
  return (
    <Typography component="span" variant="amount" sx={{ overflowWrap: 'anywhere', fontSize: { md: '0.9375rem' } }}>
      {formatDecimalCurrency(value)}
    </Typography>
  );
}

function LimitCategory({ limit }: { limit: CategoryLimitUsage }) {
  const hatches = eoraTokens.ledger.categoryHatches;
  return (
    <Stack component="span" direction="row" sx={{ alignItems: 'baseline', gap: 2 }}>
      <Box
        aria-hidden="true"
        component="span"
        sx={{
          flexShrink: 0,
          width: '0.8em',
          height: '0.8em',
          border: 1,
          backgroundImage: hatches[limit.categoryId % hatches.length],
        }}
      />
      <Box component="span" sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
        {limit.categoryName}
      </Box>
    </Stack>
  );
}

function LimitSituation({ limit }: { limit: CategoryLimitUsage }) {
  const exceeded = limit.exceededDecimal !== '0.00';
  return (
    <Typography sx={{ color: exceeded ? eoraTokens.summary.expenseInk : 'text.primary' }}>
      {exceeded ? 'Excedente' : 'Restante'} {exceeded && <span aria-hidden="true">▲ </span>}
      {formatDecimalCurrency(exceeded ? limit.exceededDecimal : limit.remainingDecimal)}
    </Typography>
  );
}

interface CategoryLimitListProps extends Omit<LimitActionsProps, 'limit'> {
  items: CategoryLimitUsage[];
}

export function CategoryLimitList({ items, ...actions }: CategoryLimitListProps) {
  const theme = useTheme();
  const desktop = useMediaQuery(theme.breakpoints.up('md'), { noSsr: true });

  if (desktop) {
    return (
      <Table
        aria-label="Limites por categoria"
        sx={{
          tableLayout: 'fixed',
          overflowWrap: 'anywhere',
          '& .MuiTableCell-root': { px: 1, py: 2 },
          '& thead .MuiTableCell-root': { borderBottom: eoraTokens.summary.panelRule, borderColor: 'text.primary' },
          '& .MuiButton-root': { whiteSpace: 'nowrap', px: 1, minWidth: 44 },
        }}
      >
        <TableHead>
          <TableRow>
            <TableCell sx={{ width: '20%' }}>Categoria</TableCell>
            <TableCell align="right" sx={{ width: '18%' }}>
              Teto mensal
            </TableCell>
            <TableCell sx={{ width: '14%' }}>Consumo</TableCell>
            <TableCell align="right" sx={{ width: '18%' }}>
              Gasto
            </TableCell>
            <TableCell align="right">Situação</TableCell>
            <TableCell align="right" sx={{ width: 104 }}>
              Ações
            </TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {items.map((limit) => (
            <TableRow key={limit.categoryId}>
              <TableCell component="th" scope="row">
                <LimitCategory limit={limit} />
              </TableCell>
              <TableCell align="right">
                <LimitAmount value={limit.amountDecimal} />
              </TableCell>
              <TableCell>
                <LimitConsumption limit={limit} />
              </TableCell>
              <TableCell align="right">
                <LimitAmount value={limit.spentDecimal} />
              </TableCell>
              <TableCell align="right">
                <LimitSituation limit={limit} />
              </TableCell>
              <TableCell>
                <LimitActions limit={limit} {...actions} />
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    );
  }

  return (
    <Stack component="ul" aria-label="Limites por categoria" spacing={4} sx={{ m: 0, p: 0, listStyle: 'none' }}>
      {items.map((limit) => (
        <Stack
          key={limit.categoryId}
          component="li"
          spacing={2}
          sx={{
            borderTop: 1,
            '&:first-of-type': { borderTop: 0, pt: 0 },
            borderColor: 'divider',
            pt: 3,
            overflowWrap: 'anywhere',
          }}
        >
          <Typography component="h2" sx={{ fontSize: eoraTokens.summary.totalSize }}>
            <LimitCategory limit={limit} />
          </Typography>
          <LimitConsumption limit={limit} />
          <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: 2, m: 0 }}>
            {columns.map(({ field, label }) => (
              <Box key={field}>
                <Typography component="dt" color="text.secondary">
                  {label}
                </Typography>
                <Box component="dd" sx={{ m: 0 }}>
                  <LimitAmount value={limit[field]} />
                </Box>
              </Box>
            ))}
          </Box>
          <LimitSituation limit={limit} />
          <LimitActions limit={limit} {...actions} />
        </Stack>
      ))}
    </Stack>
  );
}
