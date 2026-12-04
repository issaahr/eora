import { Alert, Button, CssBaseline, Stack, ThemeProvider } from '@mui/material';
import { Navigate, Outlet, Route, Routes, useLocation, useSearchParams } from 'react-router-dom';

import type { UserSessionResult } from './hooks/useUserSession';
import { useUserSession } from './hooks/useUserSession';
import { AppLayout } from './layout/AppLayout';
import { CategoryLimitsPage } from './pages/CategoryLimitsPage';
import { HistoryPage } from './pages/HistoryPage';
import { ImportsPage } from './pages/ImportsPage';
import { SavingsGoalsPage } from './pages/SavingsGoalsPage';
import { SignInPage } from './pages/SignInPage';
import { SummaryPage } from './pages/SummaryPage';
import { theme } from './theme';
import { historyLinkFilters } from './utils/historyLinks';

function HistoryRoute() {
  const [search] = useSearchParams();
  return <HistoryPage key={search.toString()} initialFilters={historyLinkFilters(search)} />;
}

function RequireSession({ result }: { result: UserSessionResult }) {
  const location = useLocation();
  return result.status === 'ready' ? (
    <Outlet key={result.user.username} />
  ) : (
    <Navigate
      to="/login"
      replace
      state={
        result.status === 'anonymous' && result.signedOut
          ? undefined
          : { returnTo: location.pathname + location.search }
      }
    />
  );
}

function AfterSignIn() {
  const location = useLocation();
  const destination: unknown = location.state?.returnTo;
  const path = typeof destination === 'string' && /^\/(?!\/)[^\\]*$/.test(destination) ? destination : '/summary';
  return <Navigate to={path} replace />;
}

export function App() {
  const session = useUserSession();
  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      {session.result.status === 'loading' || session.result.status === 'error' ? (
        <Stack component="main" sx={{ minHeight: '100dvh', justifyContent: 'center', alignItems: 'center', p: 4 }}>
          {session.result.status === 'loading' ? (
            <span role="status">Verificando acesso…</span>
          ) : (
            <Alert severity="error" action={<Button onClick={session.retry}>Tentar novamente</Button>}>
              Não foi possível verificar a sessão.
            </Alert>
          )}
        </Stack>
      ) : (
        <Routes>
          <Route
            path="/login"
            element={session.result.status === 'ready' ? <AfterSignIn /> : <SignInPage onLogin={session.login} />}
          />
          <Route element={<RequireSession result={session.result} />}>
            <Route element={<AppLayout onLogout={session.logout} />}>
              <Route path="/" element={<Navigate to="/summary" replace />} />
              <Route path="/history" element={<HistoryRoute />} />
              <Route
                path="/imports"
                element={
                  <ImportsPage
                    demoEnabled={session.result.status === 'ready' && session.result.user.demoEnabled}
                    personalLinkEnabled={session.result.status === 'ready' && session.result.user.personalLinkEnabled}
                    pluggyEnabled={session.result.status === 'ready' && session.result.user.pluggyEnabled}
                    bankConfigurationUnavailable={
                      session.result.status === 'ready' && session.result.user.bankConfigurationUnavailable
                    }
                  />
                }
              />
              <Route path="/goals" element={<SavingsGoalsPage />} />
              <Route path="/person" element={<Navigate to="/history" replace />} />
              <Route path="/transactions" element={<Navigate to="/history" replace />} />
              <Route path="/transactions/:personId" element={<Navigate to="/history" replace />} />
            </Route>
            <Route element={<AppLayout width="wide" onLogout={session.logout} />}>
              <Route path="/summary" element={<SummaryPage />} />
              <Route path="/limits" element={<CategoryLimitsPage />} />
            </Route>
          </Route>
        </Routes>
      )}
    </ThemeProvider>
  );
}
