import { CssBaseline, ThemeProvider } from '@mui/material';
import { Navigate, Route, Routes, useSearchParams } from 'react-router-dom';

import { AppLayout } from './layout/AppLayout';
import { HistoryPage } from './pages/HistoryPage';
import { SummaryPage } from './pages/SummaryPage';
import { theme } from './theme';
import { historyLinkFilters } from './utils/historyLinks';

function HistoryRoute() {
  const [search] = useSearchParams();
  return <HistoryPage key={search.toString()} initialFilters={historyLinkFilters(search)} />;
}

export function App() {
  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Routes>
        <Route element={<AppLayout />}>
          <Route path="/" element={<Navigate to="/summary" replace />} />
          <Route path="/history" element={<HistoryRoute />} />
          <Route path="/person" element={<Navigate to="/history" replace />} />
          <Route path="/transactions" element={<Navigate to="/history" replace />} />
          <Route path="/transactions/:personId" element={<Navigate to="/history" replace />} />
        </Route>
        <Route element={<AppLayout width="wide" />}>
          <Route path="/summary" element={<SummaryPage />} />
        </Route>
      </Routes>
    </ThemeProvider>
  );
}
