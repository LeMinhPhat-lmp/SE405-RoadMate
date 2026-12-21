import { useState, type FormEvent } from 'react';
import { useLogin, useNotify } from 'react-admin';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  CircularProgress,
  IconButton,
  InputAdornment,
  Stack,
  Tab,
  Tabs,
  TextField,
  Typography,
  alpha,
} from '@mui/material';
import AdminPanelSettingsRoundedIcon from '@mui/icons-material/AdminPanelSettingsRounded';
import VisibilityRoundedIcon from '@mui/icons-material/VisibilityRounded';
import VisibilityOffRoundedIcon from '@mui/icons-material/VisibilityOffRounded';
import LockOpenRoundedIcon from '@mui/icons-material/LockOpenRounded';
import { isFirebaseConfigured } from '../lib/firebase';

const devAuthAllowed = (import.meta.env.VITE_ENABLE_DEV_AUTH as string | undefined) !== 'false';

export function LoginPage() {
  const login = useLogin();
  const notify = useNotify();

  const [mode, setMode] = useState<'dev' | 'firebase'>(devAuthAllowed ? 'dev' : 'firebase');
  const [uid, setUid] = useState('dev-admin');
  const [email, setEmail] = useState('admin@dev.local');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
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
        position: 'relative',
        overflow: 'hidden',
        background:
          'radial-gradient(circle at 18% 20%, rgba(78, 168, 194, 0.28) 0%, transparent 45%), radial-gradient(circle at 82% 80%, rgba(217, 93, 57, 0.22) 0%, transparent 45%), linear-gradient(145deg, #071E26 0%, #0F4C5C 52%, #0F172A 100%)',
        p: 2,
      }}
    >
      <Card
        sx={{
          width: '100%',
          maxWidth: 460,
          borderRadius: 4,
          border: '1px solid rgba(255, 255, 255, 0.14)',
          boxShadow: '0 28px 64px rgba(2, 6, 23, 0.45)',
          backdropFilter: 'blur(14px)',
        }}
      >
        <CardContent sx={{ p: { xs: 3, sm: 4 } }}>
          <Stack spacing={2.5}>
            <Stack direction="row" spacing={1.75} alignItems="center">
              <Box
                sx={{
                  width: 48,
                  height: 48,
                  borderRadius: 3,
                  background: 'linear-gradient(135deg, #0F4C5C 0%, #2D6A7B 100%)',
                  color: 'common.white',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  boxShadow: '0 6px 16px rgba(15, 76, 92, 0.35)',
                  flexShrink: 0,
                }}
              >
                <AdminPanelSettingsRoundedIcon sx={{ fontSize: 26 }} />
              </Box>
              <Box>
                <Typography variant="h5" sx={{ fontWeight: 800, lineHeight: 1.2 }}>
                  RoadMate Admin
                </Typography>
                <Typography variant="body2" color="text.secondary" sx={{ mt: 0.25 }}>
                  Trung tâm quản trị & giám sát an toàn SOS
                </Typography>
              </Box>
            </Stack>

            {devAuthAllowed && (
              <Box
                sx={{
                  p: 0.5,
                  borderRadius: 2.5,
                  bgcolor: (t) => alpha(t.palette.text.primary, 0.05),
                }}
              >
                <Tabs
                  value={mode}
                  onChange={(_, value: 'dev' | 'firebase') => {
                    setMode(value);
                    setErrorMessage(null);
                  }}
                  variant="fullWidth"
                  TabIndicatorProps={{ style: { display: 'none' } }}
                  sx={{
                    minHeight: 38,
                    '& .MuiTab-root': {
                      minHeight: 38,
                      borderRadius: 2,
                      fontWeight: 600,
                      fontSize: '0.84rem',
                      textTransform: 'none',
                      '&.Mui-selected': {
                        bgcolor: 'background.paper',
                        color: 'primary.main',
                        boxShadow: '0 1px 4px rgba(15, 23, 42, 0.1)',
                      },
                    },
                  }}
                >
                  <Tab value="dev" label="Dev Auth (Local)" />
                  <Tab value="firebase" label="Firebase Auth" />
                </Tabs>
              </Box>
            )}

            {errorMessage && (
              <Alert severity="error" variant="outlined">
                {errorMessage}
              </Alert>
            )}

            {mode === 'firebase' && !isFirebaseConfigured && (
              <Alert severity="warning">
                Chưa cấu hình biến môi trường <code>VITE_FIREBASE_*</code>. Hãy thiết lập trong{' '}
                <code>.env</code> hoặc chuyển sang tab <strong>Dev Auth</strong> để test cục bộ.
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
                      disabled={loading}
                      helperText="Mặc định dev-admin đã được bootstrap trong appsettings.Development.json"
                    />
                    <TextField
                      label="Email quản trị (X-Dev-Email)"
                      type="email"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                      required
                      fullWidth
                      disabled={loading}
                    />
                  </>
                ) : (
                  <>
                    <TextField
                      label="Email quản trị viên"
                      type="email"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                      required
                      fullWidth
                      disabled={loading}
                      autoComplete="username"
                    />
                    <TextField
                      label="Mật khẩu"
                      type={showPassword ? 'text' : 'password'}
                      value={password}
                      onChange={(e) => setPassword(e.target.value)}
                      required
                      fullWidth
                      disabled={loading}
                      autoComplete="current-password"
                      InputProps={{
                        endAdornment: (
                          <InputAdornment position="end">
                            <IconButton
                              size="small"
                              onClick={() => setShowPassword((prev) => !prev)}
                              edge="end"
                              aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                            >
                              {showPassword ? (
                                <VisibilityOffRoundedIcon fontSize="small" />
                              ) : (
                                <VisibilityRoundedIcon fontSize="small" />
                              )}
                            </IconButton>
                          </InputAdornment>
                        ),
                      }}
                    />
                  </>
                )}

                <Button
                  type="submit"
                  variant="contained"
                  size="large"
                  disabled={loading || (mode === 'firebase' && !isFirebaseConfigured)}
                  fullWidth
                  startIcon={
                    loading ? (
                      <CircularProgress size={18} color="inherit" />
                    ) : (
                      <LockOpenRoundedIcon fontSize="small" />
                    )
                  }
                  sx={{ py: 1.25, mt: 0.5 }}
                >
                  {loading ? 'Đang xác thực...' : 'Đăng nhập quản trị'}
                </Button>
              </Stack>
            </Box>
          </Stack>
        </CardContent>
      </Card>
    </Box>
  );
}
