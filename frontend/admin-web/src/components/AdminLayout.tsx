import { AppBar, Layout, TitlePortal, useGetIdentity } from 'react-admin';
import { Box, Chip, Typography } from '@mui/material';
import AdminPanelSettingsIcon from '@mui/icons-material/AdminPanelSettings';

function RoadMateAppBar() {
  const { data: identity } = useGetIdentity();
  const mode = (identity as { mode?: string } | undefined)?.mode;

  return (
    <AppBar color="primary">
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mr: 2 }}>
        <AdminPanelSettingsIcon fontSize="small" />
        <Typography variant="subtitle1" sx={{ fontWeight: 700, letterSpacing: 0.2 }}>
          RoadMate Admin
        </Typography>
      </Box>
      <TitlePortal />
      {mode && (
        <Chip
          size="small"
          label={mode === 'dev' ? 'DEV AUTH' : 'FIREBASE'}
          color={mode === 'dev' ? 'warning' : 'success'}
          variant="filled"
          sx={{ mr: 1.5, fontWeight: 700, fontSize: 11 }}
        />
      )}
    </AppBar>
  );
}

export function AdminLayout(props: React.ComponentProps<typeof Layout>) {
  return <Layout {...props} appBar={RoadMateAppBar} />;
}
