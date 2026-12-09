import { Navigate, Route, Routes } from 'react-router-dom';

import { DemoGoals, DemoHistory, DemoImports, DemoSummary, DemoWorkspace } from './DemoWorkspace';

export function DemoRoutes() {
  return (
    <Routes>
      <Route element={<DemoWorkspace />}>
        <Route index element={<Navigate to="summary" replace />} />
        <Route path="summary" element={<DemoSummary />} />
        <Route path="history" element={<DemoHistory />} />
        <Route path="imports" element={<DemoImports />} />
        <Route path="goals" element={<DemoGoals />} />
        <Route path="*" element={<Navigate to="/demo/summary" replace />} />
      </Route>
    </Routes>
  );
}
