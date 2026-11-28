import { Box, Button, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle, Stack } from '@mui/material';
import { type FormEventHandler, type ReactNode, useId } from 'react';

interface FormDialogProps {
  title: string;
  submitLabel: string;
  busy: boolean;
  submitDisabled?: boolean;
  children: ReactNode;
  onSubmit: FormEventHandler<HTMLFormElement>;
  onClose(): void;
}

/** Compartilha a estrutura dos diálogos de formulário e mantém os botões visíveis durante a rolagem. */
export function FormDialog({
  title,
  submitLabel,
  busy,
  submitDisabled = false,
  children,
  onSubmit,
  onClose,
}: FormDialogProps) {
  const titleId = useId();

  return (
    <Dialog open fullWidth maxWidth="sm" aria-labelledby={titleId} onClose={busy ? undefined : onClose}>
      <Box
        component="form"
        aria-labelledby={titleId}
        aria-busy={busy}
        onSubmit={onSubmit}
        noValidate
        sx={{ display: 'flex', flexDirection: 'column', minHeight: 0 }}
      >
        <DialogTitle id={titleId}>{title}</DialogTitle>
        <DialogContent dividers>
          <Stack spacing={3}>{children}</Stack>
        </DialogContent>
        <DialogActions>
          <Button type="button" onClick={onClose} disabled={busy}>
            Cancelar
          </Button>
          <Button
            type="submit"
            variant="contained"
            disabled={submitDisabled || busy}
            startIcon={busy ? <CircularProgress size="1em" color="inherit" aria-hidden="true" /> : undefined}
          >
            {submitLabel}
          </Button>
        </DialogActions>
      </Box>
    </Dialog>
  );
}
