import { Button } from '@mui/material';

export function RetryButton({
  headingId,
  onRetry,
  children = 'Tentar novamente',
}: {
  headingId: string;
  onRetry: () => void;
  children?: string;
}) {
  return (
    <Button
      onClick={() => {
        // A nova consulta desmonta o alerta e seu botão durante o carregamento.
        document.getElementById(headingId)?.focus();
        onRetry();
      }}
    >
      {children}
    </Button>
  );
}
