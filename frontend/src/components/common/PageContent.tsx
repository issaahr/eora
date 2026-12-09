import { Alert, Button, Stack, Typography } from '@mui/material';
import { Component, type ReactNode, Suspense } from 'react';

class PageErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  render() {
    if (this.state.failed) {
      return (
        <Alert severity="error" action={<Button onClick={() => window.location.reload()}>Recarregar página</Button>}>
          Não foi possível abrir esta tela. Recarregue a página para tentar novamente.
        </Alert>
      );
    }
    return this.props.children;
  }
}

export function PageContent({ children, fullPage = false }: { children: ReactNode; fullPage?: boolean }) {
  return (
    <PageErrorBoundary>
      <Suspense
        fallback={
          <Stack
            component={fullPage ? 'main' : 'div'}
            sx={{ minHeight: fullPage ? '100dvh' : '10rem', alignItems: 'center', justifyContent: 'center', p: 3 }}
          >
            <Typography role="status">Carregando tela…</Typography>
          </Stack>
        }
      >
        {children}
      </Suspense>
    </PageErrorBoundary>
  );
}
