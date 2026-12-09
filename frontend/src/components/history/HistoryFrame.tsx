import { Alert, Box, Button, Typography } from '@mui/material';
import { type ReactNode, useEffect, useRef } from 'react';

import type { LoadStatus } from '../../hooks/useHistory';
import { panelFrame } from '../../theme/panelFrame';

interface HistoryFrameProps {
  children: ReactNode;
  hasMore: boolean;
  status: LoadStatus;
  onLoadMore(): Promise<void>;
}

export function HistoryFrame({ children, hasMore, status, onLoadMore }: HistoryFrameProps) {
  const frame = useRef<HTMLDivElement>(null);
  const sentinel = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!hasMore || status !== 'ready' || !sentinel.current || !frame.current || !window.IntersectionObserver) return;
    const observer = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting) void onLoadMore();
      },
      { root: frame.current, rootMargin: '0px 0px 80px' },
    );
    observer.observe(sentinel.current);
    return () => observer.disconnect();
  }, [hasMore, status, onLoadMore]);

  return (
    <Box
      ref={frame}
      role="region"
      aria-label="Histórico de lançamentos"
      tabIndex={0}
      sx={(theme) => ({
        ...panelFrame(theme),
        maxHeight: { xs: '54dvh', sm: '65dvh' },
        overflow: 'auto',
        p: 1,
        '&:focus-visible': { outline: '2px solid', outlineColor: 'primary.main' },
      })}
    >
      {children}
      {hasMore && (
        <Box ref={sentinel} sx={{ textAlign: 'center', py: 1 }}>
          {status === 'error' && <Alert severity="error">Não foi possível carregar mais lançamentos.</Alert>}
          {status === 'loading' && <Typography role="status">Carregando mais lançamentos…</Typography>}
          <Button aria-disabled={status === 'loading'} onClick={() => void onLoadMore()}>
            {status === 'error' ? 'Tentar novamente' : 'Carregar mais lançamentos'}
          </Button>
        </Box>
      )}
    </Box>
  );
}
