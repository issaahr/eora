import { Box, Button, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle, Stack } from '@mui/material';
import { type FormEventHandler, type ReactNode, useEffect, useId, useState } from 'react';

import { FramedPanel } from './FramedPanel';

interface FormDialogProps {
  inline?: boolean;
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
  inline = false,
  title,
  submitLabel,
  busy,
  submitDisabled = false,
  children,
  onSubmit,
  onClose,
}: FormDialogProps) {
  const [opener] = useState(() => document.activeElement);
  useEffect(
    () => () => {
      // O primeiro campo pode receber foco antes de o Dialog registrar o acionador.
      queueMicrotask(() => {
        if (document.activeElement === document.body && opener instanceof HTMLElement && opener.isConnected)
          opener.focus();
      });
    },
    [opener],
  );
  const titleId = useId();

  const form = (
    <Box
      component="form"
      aria-labelledby={titleId}
      aria-busy={busy}
      onSubmit={onSubmit}
      noValidate
      sx={{ display: 'flex', flexDirection: 'column', minHeight: 0 }}
    >
      <DialogTitle component="h2" id={titleId}>
        {title}
      </DialogTitle>
      <DialogContent dividers>
        <Stack spacing={3}>{children}</Stack>
      </DialogContent>
      <DialogActions>
        <Button variant="outlined" type="button" onClick={onClose} disabled={busy}>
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
  );

  if (inline)
    return (
      <FramedPanel labelledBy={titleId}>
        <Box
          onKeyDown={(event) => {
            if (event.key === 'Escape' && !busy && !event.defaultPrevented) onClose();
          }}
        >
          {form}
        </Box>
      </FramedPanel>
    );
  return (
    <Dialog open fullWidth maxWidth="sm" aria-labelledby={titleId} onClose={busy ? undefined : onClose}>
      {form}
    </Dialog>
  );
}
