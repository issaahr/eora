import {
  Button,
  Paper,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material';

import type { AccountTransaction } from '../../types/history';
import { formatDecimalCurrency } from '../../utils/currency';

interface HistoryTableProps {
  transactions: AccountTransaction[];
  actionsDisabled: boolean;
  onEdit(transaction: AccountTransaction): void;
  onDelete(transaction: AccountTransaction): void;
}

export function HistoryTable({ transactions, actionsDisabled, onEdit, onDelete }: HistoryTableProps) {
  if (transactions.length === 0) {
    return <Typography color="text.secondary">Nenhum lançamento neste mês.</Typography>;
  }

  return (
    <TableContainer component={Paper} variant="outlined">
      <Table aria-label="Lançamentos do mês" size="small">
        <TableHead>
          <TableRow>
            <TableCell>Data</TableCell>
            <TableCell>Descrição</TableCell>
            <TableCell>Conta</TableCell>
            <TableCell align="right">Valor</TableCell>
            <TableCell align="right">Ações</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {transactions.map((transaction) => (
            <TableRow key={transaction.id}>
              <TableCell>{transaction.transactionDate.split('-').reverse().join('/')}</TableCell>
              <TableCell>{transaction.description}</TableCell>
              <TableCell>{transaction.accountName}</TableCell>
              <TableCell align="right">{formatDecimalCurrency(transaction.amountDecimal)}</TableCell>
              <TableCell align="right">
                {transaction.isManualExpense && (
                  <>
                    <Button
                      size="small"
                      aria-label={`Editar ${transaction.description}`}
                      disabled={actionsDisabled}
                      onClick={() => onEdit(transaction)}
                    >
                      Editar
                    </Button>
                    <Button
                      size="small"
                      color="error"
                      aria-label={`Excluir ${transaction.description}`}
                      disabled={actionsDisabled}
                      onClick={() => onDelete(transaction)}
                    >
                      Excluir
                    </Button>
                  </>
                )}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
