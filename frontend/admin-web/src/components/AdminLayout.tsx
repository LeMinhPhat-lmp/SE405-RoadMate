import { createContext, useCallback, useContext, useEffect, useState } from 'react';
import {
  AppBar,
  Layout,
  Logout,
  Menu,
  TitlePortal,
  ToggleThemeButton,
  UserMenu,
  useDataProvider,
  useGetIdentity,
  useSidebarState,
} from 'react-admin';
import { Link as RouterLink } from 'react-router-dom';
import {
  Avatar,
  Badge,
  Box,
  Chip,
  Divider,
  LinearProgress,
  Stack,
  Tooltip,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import AdminPanelSettingsIcon from '@mui/icons-material/AdminPanelSettings';
import DashboardRoundedIcon from '@mui/icons-material/DashboardRounded';
import PeopleRoundedIcon from '@mui/icons-material/PeopleRounded';
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded';
import RouteRoundedIcon from '@mui/icons-material/RouteRounded';
import GroupsRoundedIcon from '@mui/icons-material/GroupsRounded';
import CommentRoundedIcon from '@mui/icons-material/CommentRounded';
import HistoryRoundedIcon from '@mui/icons-material/HistoryRounded';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import { subscribeGlobalRefresh } from '../lib/refreshBus';
import { SpinningRefreshButton, useGlobalBusy } from './SpinningRefreshButton';

interface AlertBadgeCounts {
  openAlerts: number;
  criticalOpenAlerts: number;
}

const AlertCountsContext = createContext<AlertBadgeCounts>({
  openAlerts: 0,
  criticalOpenAlerts: 0,
});

function useLiveAlertCounts(): AlertBadgeCounts {
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const [counts, setCounts] = useState<AlertBadgeCounts>({
    openAlerts: 0,
    criticalOpenAlerts: 0,
  });

  const fetchCounts = useCallback(async () => {
    try {
      const data = await dataProvider.getDashboard();
      setCounts({
        openAlerts: data.counts.openAlerts,
        criticalOpenAlerts: data.counts.criticalOpenAlerts,
      });
    } catch {
      // Ignore badge polling errors silently; main views handle errors explicitly.
    }
  }, [dataProvider]);

  useEffect(() => {
    void fetchCounts();
    const unsub = subscribeGlobalRefresh(() => {
      void fetchCounts();
    });
    const interval = window.setInterval(() => {
      void fetchCounts();
    }, 60_000);
    return () => {
      unsub();
      window.clearInterval(interval);
    };
  }, [fetchCounts]);

  return counts;
}

function getInitials(name?: string): string {
  if (!name) return 'A';
  const parts = name.trim().split(/\s+/);
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

function RoadMateUserMenu() {
  const { data: identity } = useGetIdentity();
  const email = (identity as { email?: string | null } | undefined)?.email;
  const mode = (identity as { mode?: string } | undefined)?.mode;

  return (
    <UserMenu
      icon={
        <Avatar
          src={identity?.avatar}
          sx={{
            width: 30,
            height: 30,
            fontSize: 12,
            fontWeight: 700,
            bgcolor: 'primary.main',
            color: 'common.white',
          }}
        >
          {getInitials(identity?.fullName)}
        </Avatar>
      }
    >
      <Box sx={{ px: 2, py: 1.5, minWidth: 224 }}>
        <Stack direction="row" spacing={1.25} alignItems="center">
          <Avatar
            src={identity?.avatar}
            sx={{
              width: 36,
              height: 36,
              fontSize: 13,
              fontWeight: 700,
              bgcolor: 'primary.main',
              color: 'common.white',
            }}
          >
            {getInitials(identity?.fullName)}
          </Avatar>
          <Box sx={{ minWidth: 0 }}>
            <Typography variant="subtitle2" noWrap>
              {identity?.fullName || 'Quản trị viên'}
            </Typography>
            <Typography variant="caption" color="text.secondary" noWrap sx={{ display: 'block' }}>
              {email || 'admin@roadmate'}
            </Typography>
          </Box>
        </Stack>
        <Stack direction="row" spacing={0.75} sx={{ mt: 1.25 }}>
          <Chip size="small" label="ADMIN" color="primary" sx={{ height: 20, fontSize: 10 }} />
          {mode && (
            <Chip
              size="small"
              label={mode === 'dev' ? 'DEV AUTH' : 'FIREBASE'}
              color={mode === 'dev' ? 'warning' : 'success'}
              variant="outlined"
              sx={{ height: 20, fontSize: 10 }}
            />
          )}
        </Stack>
      </Box>
      <Divider sx={{ my: 0.5 }} />
      <Logout />
    </UserMenu>
  );
}

function RoadMateToolbar() {
  const alertCounts = useContext(AlertCountsContext);
  const { data: identity } = useGetIdentity();
  const mode = (identity as { mode?: string } | undefined)?.mode;

  return (
    <Stack direction="row" spacing={0.75} alignItems="center" sx={{ mr: 0.5 }}>
      {alertCounts.openAlerts > 0 && (
        <Tooltip
          title={
            alertCounts.criticalOpenAlerts > 0
              ? `${alertCounts.criticalOpenAlerts} cảnh báo SOS/Crash khẩn cấp đang mở`
              : `${alertCounts.openAlerts} cảnh báo an toàn đang mở`
          }
        >
          <Chip
            component={RouterLink}
            to="/alerts"
            clickable
            size="small"
            color={alertCounts.criticalOpenAlerts > 0 ? 'error' : 'warning'}
            variant="filled"
            icon={
              <Box
                component="span"
                className={alertCounts.criticalOpenAlerts > 0 ? 'roadmate-pulse-dot' : undefined}
                sx={{
                  width: 8,
                  height: 8,
                  borderRadius: '50%',
                  bgcolor: 'common.white',
                  ml: '8px !important',
                }}
              />
            }
            label={`${alertCounts.openAlerts} SOS mở`}
            sx={{
              fontWeight: 700,
              fontSize: 12,
              display: { xs: 'none', sm: 'inline-flex' },
              mr: 0.5,
            }}
          />
        </Tooltip>
      )}
      {mode && (
        <Chip
          size="small"
          label={mode === 'dev' ? 'DEV' : 'FIREBASE'}
          color={mode === 'dev' ? 'warning' : 'success'}
          variant="outlined"
          sx={{
            fontWeight: 700,
            fontSize: 11,
            height: 24,
            display: { xs: 'none', md: 'inline-flex' },
          }}
        />
      )}
      <ToggleThemeButton />
      <SpinningRefreshButton variant="icon" tooltip="Làm mới dữ liệu" />
    </Stack>
  );
}

function RoadMateAppBar() {
  const theme = useTheme();
  const isBusy = useGlobalBusy();

  return (
    <AppBar
      alwaysOn
      color="inherit"
      elevation={0}
      toolbar={<RoadMateToolbar />}
      userMenu={<RoadMateUserMenu />}
      sx={{
        bgcolor: alpha(theme.palette.background.paper, 0.88),
        backdropFilter: 'blur(12px)',
        borderBottom: `1px solid ${theme.palette.divider}`,
        color: 'text.primary',
        '& .RaAppBar-toolbar': {
          minHeight: '60px !important',
          px: { xs: 1, sm: 2 },
          gap: 0.5,
        },
        '& .RaAppBar-menuButton': {
          color: 'text.secondary',
          '&:hover': {
            color: 'primary.main',
            bgcolor: alpha(theme.palette.primary.main, 0.08),
          },
        },
      }}
    >
      <Box
        component={RouterLink}
        to="/"
        sx={{
          display: 'flex',
          alignItems: 'center',
          gap: 1.25,
          textDecoration: 'none',
          color: 'inherit',
          mr: { xs: 1, sm: 2 },
        }}
      >
        <Box
          sx={{
            width: 32,
            height: 32,
            borderRadius: 2,
            background: 'linear-gradient(135deg, #0F4C5C 0%, #2D6A7B 100%)',
            color: 'common.white',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            boxShadow: '0 2px 8px rgba(15, 76, 92, 0.28)',
            flexShrink: 0,
          }}
        >
          <AdminPanelSettingsIcon sx={{ fontSize: 19 }} />
        </Box>
        <Box sx={{ display: { xs: 'none', sm: 'block' }, lineHeight: 1.1 }}>
          <Typography
            variant="subtitle2"
            sx={{ fontWeight: 800, letterSpacing: '-0.02em', lineHeight: 1.15 }}
          >
            RoadMate
          </Typography>
          <Typography
            variant="caption"
            color="text.secondary"
            sx={{ fontSize: 10.5, fontWeight: 600, letterSpacing: '0.04em' }}
          >
            ADMIN CONSOLE
          </Typography>
        </Box>
      </Box>

      <Divider
        orientation="vertical"
        flexItem
        sx={{ my: 1.75, mr: 1.75, display: { xs: 'none', sm: 'block' } }}
      />

      <TitlePortal
        variant="subtitle1"
        sx={{
          flex: 1,
          fontWeight: 700,
          color: 'text.primary',
          overflow: 'hidden',
          textOverflow: 'ellipsis',
          whiteSpace: 'nowrap',
        }}
      />

      {isBusy && (
        <LinearProgress
          color="primary"
          sx={{
            position: 'absolute',
            left: 0,
            right: 0,
            bottom: 0,
            height: 2.5,
            bgcolor: 'transparent',
          }}
        />
      )}
    </AppBar>
  );
}

function SidebarSectionLabel({ label, open }: { label: string; open: boolean }) {
  if (!open) {
    return <Divider sx={{ my: 1, mx: 1.5 }} />;
  }
  return (
    <Typography
      variant="overline"
      sx={{
        display: 'block',
        px: 2.5,
        pt: 1.75,
        pb: 0.5,
        fontSize: '0.68rem',
        fontWeight: 700,
        letterSpacing: '0.08em',
        color: 'text.secondary',
        opacity: 0.78,
        userSelect: 'none',
      }}
    >
      {label}
    </Typography>
  );
}

function RoadMateMenu() {
  const alertCounts = useContext(AlertCountsContext);
  const [open] = useSidebarState();

  return (
    <Menu sx={{ pt: 1 }}>
      <SidebarSectionLabel label="Tổng quan" open={open} />
      <Menu.DashboardItem
        primaryText="Tổng quan hệ thống"
        leftIcon={<DashboardRoundedIcon fontSize="small" />}
      />

      <SidebarSectionLabel label="Giám sát an toàn" open={open} />
      <Menu.Item
        to="/alerts"
        primaryText={
          <Stack
            direction="row"
            alignItems="center"
            justifyContent="space-between"
            sx={{ width: '100%', pr: 0.5 }}
          >
            <span>Cảnh báo SOS</span>
            {open && alertCounts.openAlerts > 0 && (
              <Chip
                size="small"
                label={alertCounts.openAlerts}
                color={alertCounts.criticalOpenAlerts > 0 ? 'error' : 'warning'}
                sx={{ height: 20, minWidth: 24, fontSize: 11, fontWeight: 700 }}
              />
            )}
          </Stack>
        }
        leftIcon={
          <Badge
            badgeContent={!open && alertCounts.openAlerts > 0 ? alertCounts.openAlerts : 0}
            color={alertCounts.criticalOpenAlerts > 0 ? 'error' : 'warning'}
            max={99}
          >
            <WarningAmberRoundedIcon fontSize="small" />
          </Badge>
        }
      />

      <SidebarSectionLabel label="Cộng đồng" open={open} />
      <Menu.Item
        to="/users"
        primaryText="Người dùng"
        leftIcon={<PeopleRoundedIcon fontSize="small" />}
      />
      <Menu.Item
        to="/trips"
        primaryText="Chuyến đi"
        leftIcon={<RouteRoundedIcon fontSize="small" />}
      />
      <Menu.Item
        to="/groups"
        primaryText="Nhóm đi phượt"
        leftIcon={<GroupsRoundedIcon fontSize="small" />}
      />
      <Menu.Item
        to="/comments"
        primaryText="Bình luận"
        leftIcon={<CommentRoundedIcon fontSize="small" />}
      />

      <SidebarSectionLabel label="Hệ thống" open={open} />
      <Menu.Item
        to="/audit-logs"
        primaryText="Nhật ký quản trị"
        leftIcon={<HistoryRoundedIcon fontSize="small" />}
      />
    </Menu>
  );
}

export function AdminLayout(props: React.ComponentProps<typeof Layout>) {
  const alertCounts = useLiveAlertCounts();

  return (
    <AlertCountsContext.Provider value={alertCounts}>
      <Layout
        {...props}
        appBarAlwaysOn
        appBar={RoadMateAppBar}
        menu={RoadMateMenu}
      />
    </AlertCountsContext.Provider>
  );
}
