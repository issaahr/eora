import { AppBar, Box, Container, Link, Toolbar } from '@mui/material';
import type { Theme } from '@mui/material/styles';
import { Link as RouterLink, NavLink, Outlet } from 'react-router-dom';

import { eoraTokens } from '../theme/eoraTokens';
import { EoraMark } from './EoraMark';

const navigation = [
  { to: '/summary', label: 'Resumo' },
  { to: '/history', label: 'Livro-caixa' },
];
const bottomInset = 'env(safe-area-inset-bottom)';
function horizontalPadding(theme: Theme, gutter = 4) {
  return {
    paddingLeft: `max(${theme.spacing(gutter)}, env(safe-area-inset-left))`,
    paddingRight: `max(${theme.spacing(gutter)}, env(safe-area-inset-right))`,
  };
}

export function AppLayout({ width = 'standard' }: { width?: 'standard' | 'wide' }) {
  const maxWidth = width === 'wide' ? false : 'lg';
  const containerGutters = (theme: Theme) => ({
    ...horizontalPadding(theme),
    ...(width === 'wide' && {
      [theme.breakpoints.up('sm')]: horizontalPadding(theme, eoraTokens.layout.wideGutter),
    }),
  });
  return (
    <Box sx={{ minHeight: '100dvh', bgcolor: 'background.default' }}>
      <AppBar
        position="static"
        color="transparent"
        elevation={0}
        sx={{ bgcolor: 'chrome', borderBottom: `${eoraTokens.chromeBorder} solid`, borderColor: 'text.primary' }}
      >
        <Container maxWidth={maxWidth} disableGutters sx={containerGutters}>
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
              to="/"
              aria-label="Eora, início"
              color="text.primary"
              variant="h4"
              underline="none"
              sx={{ display: 'inline-flex', alignItems: 'center', gap: 2, minHeight: eoraTokens.touchTarget }}
            >
              <EoraMark />
              <Box component="span" aria-hidden="true">
                e
                <Box component="span" sx={{ color: 'primary.main' }}>
                  o
                </Box>
                ra
              </Box>
            </Link>
            <Box
              component="nav"
              aria-label="Navegação principal"
              sx={(theme) => ({
                display: { xs: 'grid', sm: 'flex' },
                gridAutoFlow: 'column',
                gridAutoColumns: '1fr',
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
                  component={NavLink}
                  to={to}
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
                    px: 2,
                    color: 'text.secondary',
                    '&:hover, &[aria-current="page"]': { color: 'text.primary' },
                    '&[aria-current="page"]::after': {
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
          </Toolbar>
        </Container>
      </AppBar>

      <Container
        component="main"
        maxWidth={maxWidth}
        disableGutters
        sx={(theme) => ({
          ...containerGutters(theme),
          pt: { xs: 4, sm: width === 'wide' ? 6 : 8 },
          pb: {
            xs: `calc(${theme.spacing(4)} + ${eoraTokens.mobileNavigationHeight} + ${bottomInset})`,
            sm: 8,
          },
        })}
      >
        <Outlet />
      </Container>
    </Box>
  );
}
