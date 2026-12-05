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
  cancelLabel?: string;
  confirmLabel?: string;
  emphasizeCancel?: boolean;
  confirmColor?: 'primary' | 'error';
  isConfirming?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
  onExited?: () => void;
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
  cancelLabel = 'Cancelar',
  confirmLabel = 'Confirmar',
  confirmColor = 'error',
  emphasizeCancel = false,
  isConfirming = false,
  onConfirm,
  onCancel,
  onExited,
}: ConfirmDialogProps) {
  const messageId = useId();

  return (
    <Dialog
      open={open}
      fullWidth
      maxWidth="xs"
      aria-describedby={messageId}
      slotProps={{ transition: { onExited } }}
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
        <Button
          variant={emphasizeCancel ? 'contained' : 'outlined'}
          autoFocus
          onClick={onCancel}
          disabled={isConfirming}
        >
          {cancelLabel}
        </Button>

        <Button
          color={confirmColor}
          variant={emphasizeCancel ? 'outlined' : 'contained'}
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
