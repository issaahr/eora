import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Box, Button, Divider, Link, Stack, TextField, Typography } from '@mui/material';
import { isAxiosError } from 'axios';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link as RouterLink } from 'react-router-dom';
import { z } from 'zod';

import { FramedPanel } from '../components/common/FramedPanel';
import { EoraBrand } from '../layout/EoraBrand';
import { EoraMark } from '../layout/EoraMark';
import { eoraTokens } from '../theme/eoraTokens';
import type { LoginRequest } from '../types/session';

const signInSchema = z.object({
  username: z.string().trim().min(1, 'Informe o usuário.').max(100, 'Use até 100 caracteres no usuário.'),
  password: z.string().min(1, 'Informe a senha.').max(1024, 'Use até 1024 caracteres na senha.'),
});

function DemoWelcome({ onAccount }: { onAccount(): void }) {
  const demoUrl = import.meta.env.VITE_DEMO_URL;

  return (
    <Stack spacing={3} sx={{ textAlign: { xs: 'center', sm: 'left' } }}>
      <Box sx={{ display: { sm: 'none' } }}>
        <EoraMark size={136} />
      </Box>
      <Typography id="sign-in-title" component="h1" variant="h3">
        Veja a Eora funcionando
      </Typography>
      <Typography sx={{ display: { xs: 'none', sm: 'block' }, fontSize: '1.25rem' }}>
        Explore uma conta com lançamentos fictícios. Simule uma importação e acompanhe o resultado no balanço do mês.
        Sem cadastro.
      </Typography>
      <Typography sx={{ display: { sm: 'none' } }}>
        Conta de demonstração com lançamentos fictícios. Sem cadastro.
      </Typography>
      {demoUrl ? (
        <Button href={demoUrl} variant="contained" sx={{ minHeight: 60 }}>
          Experimentar a demonstração
        </Button>
      ) : (
        <Button variant="contained" sx={{ minHeight: 60 }} component={RouterLink} to="/demo/summary">
          Experimentar a demonstração
        </Button>
      )}
      <Typography align="center" variant="body2" color="text.secondary">
        Você vai ver: Resumo · Livro-caixa · Importar · Metas
      </Typography>
      <Divider>ou</Divider>
      <Button variant="outlined" onClick={onAccount}>
        Entrar com minha conta
      </Button>
      <Typography
        align="center"
        variant="body2"
        color="text.secondary"
        sx={{ display: { xs: 'none', sm: 'block' }, fontStyle: 'italic' }}
      >
        Os dados da demonstração são fictícios.
      </Typography>
    </Stack>
  );
}

export function SignInPage({
  privateEntry,
  onLogin,
}: {
  privateEntry: boolean;
  onLogin(request: LoginRequest): Promise<void>;
}) {
  const [account, setAccount] = useState(privateEntry);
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

  function changeMode(showAccount: boolean) {
    setError('');
    setAccount(showAccount);
  }

  return (
    <Stack sx={{ minHeight: '100dvh' }}>
      <Box
        component="header"
        aria-label="Eora"
        sx={{ px: { xs: 5, sm: 9 }, py: 2, bgcolor: 'chrome', borderBottom: 3, borderColor: 'text.primary' }}
      >
        <EoraBrand />
      </Box>
      <Box component="main" sx={{ flex: 1, display: 'grid', placeItems: 'center', px: 5, py: 6 }}>
        <Box
          sx={(theme) => ({
            width: '100%',
            maxWidth: '32.5rem',
            '& > section': { p: { xs: 0, sm: 9 } },
            [theme.breakpoints.down('sm')]: { '& > section': { border: 0, boxShadow: 'none', bgcolor: 'transparent' } },
          })}
        >
          <FramedPanel labelledBy="sign-in-title">
            <Stack spacing={4}>
              <Box
                sx={{
                  display: { xs: account ? 'flex' : 'none', sm: 'flex' },
                  gap: 3,
                  alignItems: 'center',
                  pb: 4,
                  borderBottom: eoraTokens.summary.panelRule,
                }}
              >
                <EoraMark size={92} />
                <Box>
                  <Typography aria-label="Eora" variant="h1" component="p">
                    e
                    <Box component="span" sx={{ color: 'primary.main' }}>
                      o
                    </Box>
                    ra
                  </Typography>
                  <Typography color="text.secondary" sx={{ fontStyle: 'italic' }}>
                    a gata que guarda a conta
                  </Typography>
                </Box>
              </Box>
              {account ? (
                <Stack spacing={3} component="form" onSubmit={(event) => void signIn(event)} noValidate>
                  {!privateEntry && (
                    <Link
                      component="button"
                      type="button"
                      color="text.secondary"
                      onClick={() => changeMode(false)}
                      sx={{ alignSelf: 'start' }}
                    >
                      ‹ Voltar para a demonstração
                    </Link>
                  )}
                  <Typography id="sign-in-title" component="h1" variant="h3">
                    Entrar com a sua conta
                  </Typography>
                  {error && <Alert severity="error">{error}</Alert>}
                  <TextField
                    autoFocus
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
                  {!privateEntry && (
                    <Typography align="center" color="text.secondary">
                      Só quer conhecer?{' '}
                      <Link component="button" type="button" onClick={() => changeMode(false)}>
                        Experimentar a demonstração
                      </Link>
                    </Typography>
                  )}
                </Stack>
              ) : (
                <DemoWelcome onAccount={() => changeMode(true)} />
              )}
            </Stack>
          </FramedPanel>
        </Box>
      </Box>
    </Stack>
  );
}
