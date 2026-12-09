import { Alert, AppBar, Box, Button, Container, Link, Toolbar } from '@mui/material';
import type { Theme } from '@mui/material/styles';
import { useState } from 'react';
import { Link as RouterLink, NavLink, Outlet, useLocation, useMatch } from 'react-router-dom';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { PageContent } from '../components/common/PageContent';
import { eoraTokens } from '../theme/eoraTokens';
import { monthlyLink, reportingMonth } from '../utils/reportingMonth';
import { EoraBrand } from './EoraBrand';

const navigation = [
  { to: '/summary', label: 'Resumo' },
  { to: '/history', label: 'Livro-caixa' },
  { to: '/imports', label: 'Importar' },
  { to: '/goals', label: 'Metas' },
];
const bottomInset = 'env(safe-area-inset-bottom)';
function horizontalPadding(theme: Theme, gutter: number = eoraTokens.layout.mobileGutter) {
  return {
    paddingLeft: `max(${theme.spacing(gutter)}, env(safe-area-inset-left))`,
    paddingRight: `max(${theme.spacing(gutter)}, env(safe-area-inset-right))`,
  };
}

export function AppLayout({
  onLogout,
  demo = false,
  children,
}: {
  onLogout(): Promise<void>;
  demo?: boolean;
  children?: React.ReactNode;
}) {
  const location = useLocation();
  const month = reportingMonth(new URLSearchParams(location.search));
  const inLimits = useMatch('/limits');
  const [confirmLogout, setConfirmLogout] = useState(false);
  const [signingOut, setSigningOut] = useState(false);
  const [logoutFailed, setLogoutFailed] = useState(false);

  async function logout() {
    setSigningOut(true);
    setLogoutFailed(false);
    try {
      await onLogout();
    } catch {
      setLogoutFailed(true);
    } finally {
      setConfirmLogout(false);
      setSigningOut(false);
    }
  }

  const containerGutters = (theme: Theme) => ({
    maxWidth: eoraTokens.layout.maxWidth,
    ...horizontalPadding(theme),
    [theme.breakpoints.up('sm')]: horizontalPadding(theme, eoraTokens.layout.desktopGutter),
  });
  return (
    <Box sx={{ minHeight: '100dvh', bgcolor: 'background.default' }}>
      <ConfirmDialog
        open={confirmLogout}
        title={demo ? 'Sair da demonstração?' : 'Sair da Eora?'}
        message={
          demo
            ? 'A simulação será reiniciada na próxima visita.'
            : 'Você precisará entrar novamente para ver seu Livro-caixa.'
        }
        cancelLabel="Ficar"
        emphasizeCancel
        confirmLabel="Sair"
        confirmColor="primary"
        isConfirming={signingOut}
        onCancel={() => setConfirmLogout(false)}
        onConfirm={() => void logout()}
      />
      <AppBar
        position="static"
        color="transparent"
        elevation={0}
        sx={{ bgcolor: 'chrome', borderBottom: `${eoraTokens.chromeBorder} solid`, borderColor: 'text.primary' }}
      >
        <Container maxWidth={false} disableGutters sx={containerGutters}>
          <Toolbar
            disableGutters
            sx={(theme) => ({
              gap: { sm: 8 },
              py: 2,
              paddingTop: `max(${theme.spacing(2)}, env(safe-area-inset-top))`,
            })}
          >
            <Link
              component={RouterLink}
              to={demo ? '/demo/summary' : monthlyLink('/summary', month)}
              aria-label="Eora, início"
              color="text.primary"
              variant="h4"
              underline="none"
              sx={{ display: 'inline-flex', alignItems: 'center', gap: 2, minHeight: eoraTokens.touchTarget }}
            >
              <EoraBrand />
            </Link>
            <Box
              component="nav"
              aria-label="Navegação principal"
              sx={(theme) => ({
                display: { xs: 'grid', sm: 'flex' },
                gridAutoFlow: 'column',
                gridAutoColumns: 'auto',
                gap: { sm: 4 },
                position: { xs: 'fixed', sm: 'static' },
                inset: { xs: 'auto 0 0', sm: 'auto' },
                bgcolor: 'chrome',
                borderTop: { xs: `${eoraTokens.chromeBorder} solid`, sm: 'none' },
                borderColor: 'text.primary',
                pb: { xs: bottomInset, sm: 0 },
                zIndex: theme.zIndex.appBar,
                [theme.breakpoints.down('sm')]: horizontalPadding(theme),
              })}
            >
              {navigation.map(({ to, label }) => (
                <Link
                  key={to}
                  data-section-active={to === '/summary' && inLimits ? true : undefined}
                  component={NavLink}
                  to={demo ? `/demo${to}` : to === '/summary' || to === '/history' ? monthlyLink(to, month) : to}
                  end
                  variant="button"
                  underline="none"
                  sx={{
                    position: 'relative',
                    display: 'inline-flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    minHeight: {
                      xs: `calc(${eoraTokens.mobileNavigationHeight} - ${eoraTokens.chromeBorder})`,
                      sm: eoraTokens.touchTarget,
                    },
                    px: { xs: 0.5, sm: 2 },
                    textAlign: 'center',
                    whiteSpace: 'nowrap',
                    fontSize: { xs: eoraTokens.typography.small, sm: eoraTokens.typography.label },
                    lineHeight: eoraTokens.typography.bodyLineHeight,
                    color: 'text.secondary',
                    '&:hover, &[aria-current="page"], &[data-section-active]': { color: 'text.primary' },
                    '&[aria-current="page"]::after, &[data-section-active]::after': {
                      content: '""',
                      position: 'absolute',
                      inset: { xs: '0 0 auto', sm: 'auto 0 0' },
                      height: eoraTokens.activeMarker,
                      bgcolor: 'primary.main',
                    },
                  }}
                >
                  {label}
                </Link>
              ))}
            </Box>
            <Button color="inherit" sx={{ ml: 'auto' }} disabled={signingOut} onClick={() => setConfirmLogout(true)}>
              {signingOut ? 'Saindo…' : 'Sair'}
            </Button>
          </Toolbar>
        </Container>
      </AppBar>

      <Container
        component="main"
        maxWidth={false}
        disableGutters
        sx={(theme) => ({
          ...containerGutters(theme),
          pt: { xs: 4, sm: 6 },
          pb: {
            xs: `calc(${theme.spacing(4)} + ${eoraTokens.mobileNavigationHeight} + ${bottomInset})`,
            sm: 8,
          },
        })}
      >
        {logoutFailed && (
          <Alert severity="error" sx={{ mb: 4 }}>
            Não foi possível sair. Tente novamente.
          </Alert>
        )}
        <PageContent key={location.pathname}>{children ?? <Outlet />}</PageContent>
      </Container>
    </Box>
  );
}
