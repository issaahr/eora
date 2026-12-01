import {
  Alert,
  Button,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
} from '@mui/material';
import { useId } from 'react';

interface ConfirmDialogProps {
  open: boolean;
  title: string;
  message: string;
  error?: string;
  confirmLabel?: string;
  confirmColor?: 'primary' | 'error';
  isConfirming?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

/**
 * Dialog genérico para confirmação de ações destrutivas.
 * `isConfirming` desabilita os botões e mostra um spinner enquanto
 * a ação assíncrona (ex: delete) está em andamento, evitando cliques
 * duplicados.
 */
export function ConfirmDialog({
  open,
  title,
  message,
  error,
  confirmLabel = 'Confirmar',
  confirmColor = 'error',
  isConfirming = false,
  onConfirm,
  onCancel,
}: ConfirmDialogProps) {
  const messageId = useId();

  return (
    <Dialog
      open={open}
      fullWidth
      maxWidth="xs"
      aria-describedby={messageId}
      onClose={isConfirming ? undefined : onCancel}
    >
      <DialogTitle>{title}</DialogTitle>

      <DialogContent dividers>
        <DialogContentText id={messageId}>{message}</DialogContentText>
        {error && (
          <Alert severity="error" sx={{ mt: 3 }}>
            {error}
          </Alert>
        )}
      </DialogContent>

      <DialogActions>
        <Button autoFocus onClick={onCancel} disabled={isConfirming}>
          Cancelar
        </Button>

        <Button
          color={confirmColor}
          variant="contained"
          onClick={onConfirm}
          disabled={isConfirming}
          startIcon={isConfirming ? <CircularProgress size="1em" color="inherit" aria-hidden="true" /> : undefined}
        >
          {confirmLabel}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
