import { Button } from '@mui/material';
import { Link as RouterLink } from 'react-router-dom';

export function DemoLink() {
  const url = import.meta.env.VITE_DEMO_URL;
  return url ? (
    <Button href={url} variant="contained" sx={{ minHeight: 60 }}>
      Experimentar a demonstração
    </Button>
  ) : (
    <Button component={RouterLink} to="/demo/summary" variant="contained" sx={{ minHeight: 60 }}>
      Experimentar a demonstração
    </Button>
  );
}
