import { CssBaseline, ThemeProvider } from '@mui/material';
import { Navigate, Route, Routes } from 'react-router-dom';

import { AppLayout } from './layout/AppLayout';
import { HistoryPage } from './pages/HistoryPage';
import { theme } from './theme';

export function App() {
  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Routes>
        <Route element={<AppLayout />}>
          <Route path="/" element={<Navigate to="/history" replace />} />
          <Route path="/history" element={<HistoryPage />} />
          <Route path="/person" element={<Navigate to="/history" replace />} />
          <Route path="/transactions" element={<Navigate to="/history" replace />} />
          <Route path="/transactions/:personId" element={<Navigate to="/history" replace />} />
          <Route path="/summary" element={<Navigate to="/history" replace />} />
        </Route>
      </Routes>
    </ThemeProvider>
  );
}
