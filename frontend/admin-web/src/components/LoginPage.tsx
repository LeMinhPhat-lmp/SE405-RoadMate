import { useState, type FormEvent } from 'react';
import { useLogin, useNotify } from 'react-admin';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  CircularProgress,
  Stack,
  Tab,
  Tabs,
  TextField,
  Typography,
} from '@mui/material';
import AdminPanelSettingsIcon from '@mui/icons-material/AdminPanelSettings';
import { isFirebaseConfigured } from '../lib/firebase';

const devAuthAllowed = (import.meta.env.VITE_ENABLE_DEV_AUTH as string | undefined) !== 'false';

export function LoginPage() {
  const login = useLogin();
  const notify = useNotify();

  const [mode, setMode] = useState<'dev' | 'firebase'>(devAuthAllowed ? 'dev' : 'firebase');
  const [uid, setUid] = useState('dev-admin');
  const [email, setEmail] = useState('admin@dev.local');
  const [password, setPassword] = useState('');
  const [loading, setLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setLoading(true);
    setErrorMessage(null);
    try {
      await login({
        mode,
        uid,
        email,
        password,
        devRole: mode === 'dev' ? 'admin' : undefined,
      });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Đăng nhập thất bại.';
      setErrorMessage(message);
      notify(message, { type: 'error' });
    } finally {
      setLoading(false);
    }
  };

  return (
    <Box
      sx={{
        minHeight: '100vh',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        background: 'linear-gradient(135deg, #0A333E 0%, #0F4C5C 55%, #1E293B 100%)',
        p: 2,
      }}
    >
      <Card sx={{ width: '100%', maxWidth: 440, borderRadius: 3, boxShadow: 10 }}>
        <CardContent sx={{ p: 4 }}>
          <Stack spacing={2.5}>
            <Stack direction="row" spacing={1.5} alignItems="center">
              <Box
                sx={{
                  width: 44,
                  height: 44,
                  borderRadius: 2,
                  bgcolor: 'primary.main',
                  color: 'common.white',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                }}
              >
                <AdminPanelSettingsIcon />
              </Box>
              <Box>
                <Typography variant="h5">RoadMate Admin</Typography>
                <Typography variant="body2" color="text.secondary">
                  Quản trị người dùng, kiểm duyệt nội dung & giám sát SOS
                </Typography>
              </Box>
            </Stack>

            {devAuthAllowed && (
              <Tabs
                value={mode}
                onChange={(_, value: 'dev' | 'firebase') => {
                  setMode(value);
                  setErrorMessage(null);
                }}
                variant="fullWidth"
              >
                <Tab value="dev" label="Dev Auth" />
                <Tab value="firebase" label="Firebase Auth" />
              </Tabs>
            )}

            {errorMessage && <Alert severity="error">{errorMessage}</Alert>}

            {mode === 'firebase' && !isFirebaseConfigured && (
              <Alert severity="warning">
                Chưa cấu hình biến môi trường <code>VITE_FIREBASE_*</code>. Hãy thiết lập trong{' '}
                <code>.env</code> hoặc chuyển sang tab Dev Auth để test cục bộ.
              </Alert>
            )}

            <Box component="form" onSubmit={handleSubmit}>
              <Stack spacing={2}>
                {mode === 'dev' ? (
                  <>
                    <TextField
                      label="Dev Firebase UID (X-Dev-Uid)"
                      value={uid}
                      onChange={(e) => setUid(e.target.value)}
                      required
                      fullWidth
                      helperText="Mặc định dev-admin đã được bootstrap trong appsettings.Development.json"
                    />
                    <TextField
                      label="Email (X-Dev-Email)"
                      type="email"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                      required
                      fullWidth
                    />
                  </>
                ) : (
                  <>
                    <TextField
                      label="Admin Email"
                      type="email"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                      required
                      fullWidth
                      autoComplete="username"
                    />
                    <TextField
                      label="Mật khẩu"
                      type="password"
                      value={password}
                      onChange={(e) => setPassword(e.target.value)}
                      required
                      fullWidth
                      autoComplete="current-password"
                    />
                  </>
                )}

                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  disabled={loading || (mode === 'firebase' && !isFirebaseConfigured)}
                  fullWidth
                >
                  {loading ? <CircularProgress size={22} color="inherit" /> : 'Đăng nhập quản trị'}
                </Button>
              </Stack>
            </Box>
          </Stack>
        </CardContent>
      </Card>
    </Box>
  );
}
