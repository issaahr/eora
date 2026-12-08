import { Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, LinearProgress, Stack } from '@mui/material';
import { type FormEventHandler, type ReactNode, useEffect, useId, useRef, useState } from 'react';

import { eoraTokens } from '../../theme/eoraTokens';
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
  const submitButton = useRef<HTMLButtonElement>(null);
  const inlineContainer = useRef<HTMLDivElement>(null);
  const wasBusy = useRef(false);
  useEffect(() => {
    if (wasBusy.current && !busy && document.activeElement === inlineContainer.current) submitButton.current?.focus();
    wasBusy.current = busy;
  }, [busy]);

  const form = (
    <Box
      component="form"
      aria-labelledby={titleId}
      aria-busy={busy}
      onSubmit={(event) => {
        // Mantenha o foco no painel enquanto os controles ficam desativados.
        inlineContainer.current?.focus();
        onSubmit(event);
      }}
      noValidate
      sx={{ display: 'flex', flexDirection: 'column', minHeight: 0 }}
    >
      <DialogTitle
        component="h2"
        id={titleId}
        sx={
          inline ? { typography: 'button', px: 0, pt: 0, pb: 2, borderBottom: eoraTokens.summary.panelRule } : undefined
        }
      >
        {title}
      </DialogTitle>
      <DialogContent dividers sx={inline ? { '&.MuiDialogContent-dividers': { px: 0 } } : undefined}>
        <Stack spacing={3}>{children}</Stack>
      </DialogContent>
      {busy && <LinearProgress aria-label="Salvando…" sx={{ mx: inline ? 0 : eoraTokens.dialog.inset }} />}
      <DialogActions sx={inline ? { px: 0, pb: 0 } : undefined}>
        <Button variant="outlined" type="button" onClick={onClose} disabled={busy}>
          Cancelar
        </Button>
        <Button type="submit" variant="contained" disabled={submitDisabled || busy}>
          {submitLabel}
        </Button>
      </DialogActions>
    </Box>
  );

  if (inline)
    return (
      <FramedPanel labelledBy={titleId}>
        <Box
          ref={inlineContainer}
          tabIndex={-1}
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
