import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Box, Button, Stack, TextField, Typography } from '@mui/material';
import { isAxiosError } from 'axios';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';

import { FramedPanel } from '../components/common/FramedPanel';
import { EoraBrand } from '../layout/EoraBrand';
import { eoraTokens } from '../theme/eoraTokens';
import type { LoginRequest } from '../types/session';

const signInSchema = z.object({
  username: z.string().trim().min(1, 'Informe o usuário.').max(100, 'Use até 100 caracteres no usuário.'),
  password: z.string().min(1, 'Informe a senha.').max(1024, 'Use até 1024 caracteres na senha.'),
});

export function SignInPage({ onLogin }: { onLogin(request: LoginRequest): Promise<void> }) {
  const [error, setError] = useState('');
  const { handleSubmit, register, formState } = useForm<LoginRequest>({
    resolver: zodResolver(signInSchema),
    defaultValues: { username: '', password: '' },
  });

  const signIn = handleSubmit(async (request) => {
    setError('');
    try {
      await onLogin(request);
    } catch (failure) {
      const status = isAxiosError(failure) ? failure.response?.status : undefined;
      if (status === 401) setError('Usuário ou senha inválidos.');
      else if (status === 429) setError('Limite de tentativas atingido. Aguarde antes de tentar novamente.');
      else setError('Não foi possível entrar. Tente novamente.');
    }
  });

  return (
    <Box component="main" sx={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', px: 6, py: 8 }}>
      <Box sx={{ width: '100%', maxWidth: '28rem' }}>
        <FramedPanel labelledBy="sign-in-title">
          <Stack spacing={4} component="form" onSubmit={(event) => void signIn(event)} noValidate>
            <Stack spacing={3} sx={{ pb: 4, borderBottom: eoraTokens.summary.panelRule, borderColor: 'text.primary' }}>
              <EoraBrand />
              <Typography id="sign-in-title" component="h1" variant="h3">
                Entrar no Eora
              </Typography>
            </Stack>
            {error && <Alert severity="error">{error}</Alert>}
            <TextField
              label="Usuário"
              autoComplete="username"
              {...register('username')}
              error={!!formState.errors.username}
              helperText={formState.errors.username?.message}
              disabled={formState.isSubmitting}
            />
            <TextField
              label="Senha"
              type="password"
              autoComplete="current-password"
              {...register('password')}
              error={!!formState.errors.password}
              helperText={formState.errors.password?.message}
              disabled={formState.isSubmitting}
            />
            <Button type="submit" variant="contained" disabled={formState.isSubmitting}>
              {formState.isSubmitting ? 'Entrando…' : 'Entrar'}
            </Button>
          </Stack>
        </FramedPanel>
      </Box>
    </Box>
  );
}
