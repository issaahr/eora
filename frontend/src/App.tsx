import { Alert, Button, CssBaseline, Stack, ThemeProvider } from '@mui/material';
import { Navigate, Outlet, Route, Routes, useLocation, useSearchParams } from 'react-router-dom';

import { DemoLink } from './components/common/DemoLink';
import type { UserSessionResult } from './hooks/useUserSession';
import { useUserSession } from './hooks/useUserSession';
import { AppLayout } from './layout/AppLayout';
import { CategoryLimitsPage } from './pages/CategoryLimitsPage';
import { DemoGoals, DemoHistory, DemoImports, DemoSummary, DemoWorkspace } from './pages/DemoWorkspace';
import { HistoryPage } from './pages/HistoryPage';
import { ImportsPage } from './pages/ImportsPage';
import { SavingsGoalsPage } from './pages/SavingsGoalsPage';
import { SignInPage } from './pages/SignInPage';
import { SummaryPage } from './pages/SummaryPage';
import { theme } from './theme';
import { historyLinkFilters } from './utils/historyLinks';
import { reportingMonth, withReportingMonth } from './utils/reportingMonth';

function HistoryRoute() {
  const [search] = useSearchParams();
  const filters = historyLinkFilters(search);
  return <HistoryPage key={JSON.stringify(filters)} initialFilters={filters} />;
}

function MonthlyRoute() {
  const location = useLocation();
  const [search] = useSearchParams();
  const month = reportingMonth(search);
  if (search.getAll('mes').length === 1 && search.get('mes') === month && !search.has('month')) return <Outlet />;
  return (
    <Navigate
      replace
      state={location.state}
      to={{ pathname: location.pathname, search: withReportingMonth(search, month).toString(), hash: location.hash }}
    />
  );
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

function PersonalApp({ privateEntry }: { privateEntry: boolean }) {
  const session = useUserSession();
  const { pathname } = useLocation();
  const showDemo = !privateEntry && (pathname === '/' || pathname === '/login');
  return (
    <>
      {session.result.status === 'loading' || session.result.status === 'error' ? (
        <Stack component="main" sx={{ minHeight: '100dvh', justifyContent: 'center', alignItems: 'center', p: 4 }}>
          {session.result.status === 'loading' ? (
            <span role="status">Verificando acesso…</span>
          ) : (
            <Alert severity="error" action={<Button onClick={session.retry}>Tentar novamente</Button>}>
              Não foi possível verificar a sessão.
            </Alert>
          )}
          {showDemo && <DemoLink />}
        </Stack>
      ) : (
        <Routes>
          <Route
            path="/login"
            element={
              session.result.status === 'ready' ? (
                <AfterSignIn />
              ) : (
                <SignInPage privateEntry={privateEntry} onLogin={session.login} />
              )
            }
          />
          <Route path="*" element={<Navigate to="/" replace />} />
          <Route element={<RequireSession result={session.result} />}>
            <Route element={<AppLayout onLogout={session.logout} />}>
              <Route path="/" element={<Navigate to="/summary" replace />} />
              <Route element={<MonthlyRoute />}>
                <Route path="/history" element={<HistoryRoute />} />
              </Route>
              <Route path="/person" element={<Navigate to="/history" replace />} />
              <Route path="/transactions" element={<Navigate to="/history" replace />} />
              <Route path="/transactions/:personId" element={<Navigate to="/history" replace />} />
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
              <Route element={<MonthlyRoute />}>
                <Route path="/summary" element={<SummaryPage />} />
                <Route path="/limits" element={<CategoryLimitsPage />} />
              </Route>
              <Route path="/goals" element={<SavingsGoalsPage />} />
            </Route>
          </Route>
        </Routes>
      )}
    </>
  );
}

export function App() {
  const privateEntry = import.meta.env.VITE_PRIVATE_ENTRY === 'true';
  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Routes>
        {!privateEntry && (
          <Route path="demo" element={<DemoWorkspace />}>
            <Route index element={<Navigate to="summary" replace />} />
            <Route path="summary" element={<DemoSummary />} />
            <Route path="history" element={<DemoHistory />} />
            <Route path="imports" element={<DemoImports />} />
            <Route path="goals" element={<DemoGoals />} />
            <Route path="*" element={<Navigate to="/demo/summary" replace />} />
          </Route>
        )}
        <Route path="*" element={<PersonalApp privateEntry={privateEntry} />} />
      </Routes>
    </ThemeProvider>
  );
}
