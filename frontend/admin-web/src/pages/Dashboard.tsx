import { useCallback, useEffect, useRef, useState } from 'react';
import { Title, useDataProvider, useNotify } from 'react-admin';
import { Link as RouterLink } from 'react-router-dom';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  CardHeader,
  Chip,
  Divider,
  Grid,
  IconButton,
  List,
  ListItemButton,
  ListItemText,
  Skeleton,
  Stack,
  Tooltip as MuiTooltip,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import PeopleRoundedIcon from '@mui/icons-material/PeopleRounded';
import RouteRoundedIcon from '@mui/icons-material/RouteRounded';
import GroupsRoundedIcon from '@mui/icons-material/GroupsRounded';
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded';
import ArrowForwardRoundedIcon from '@mui/icons-material/ArrowForwardRounded';
import LocationOnRoundedIcon from '@mui/icons-material/LocationOnRounded';
import VerifiedUserRoundedIcon from '@mui/icons-material/VerifiedUserRounded';
import HistoryRoundedIcon from '@mui/icons-material/HistoryRounded';
import AccessTimeRoundedIcon from '@mui/icons-material/AccessTimeRounded';
import {
  Area,
  AreaChart,
  CartesianGrid,
  Legend,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminDashboardResponse } from '../types/admin';
import { beginGlobalBusy, subscribeGlobalRefresh } from '../lib/refreshBus';
import { SpinningRefreshButton } from '../components/SpinningRefreshButton';
import { formatDateTime, formatRelativeTime } from '../components/UiPrimitives';

function KpiCard(props: {
  title: string;
  value: number;
  subtitle: string;
  icon: React.ReactNode;
  accentColor: string;
  to: string;
  highlight?: boolean;
}) {
  const theme = useTheme();
  return (
    <Card
      component={RouterLink}
      to={props.to}
      sx={{
        height: '100%',
        display: 'flex',
        flexDirection: 'column',
        textDecoration: 'none',
        color: 'inherit',
        position: 'relative',
        overflow: 'hidden',
        borderColor: props.highlight ? alpha(props.accentColor, 0.45) : undefined,
        transition: 'transform 160ms ease, box-shadow 160ms ease, border-color 160ms ease',
        '&:hover': {
          transform: 'translateY(-2px)',
          borderColor: alpha(props.accentColor, 0.5),
          boxShadow:
            theme.palette.mode === 'dark'
              ? `0 8px 24px ${alpha('#000', 0.4)}`
              : `0 8px 24px ${alpha(props.accentColor, 0.12)}`,
          '& .kpi-arrow': {
            transform: 'translateX(3px)',
            opacity: 1,
          },
        },
      }}
    >
      <Box
        sx={{
          position: 'absolute',
          top: 0,
          left: 0,
          right: 0,
          height: 3,
          bgcolor: props.accentColor,
          opacity: props.highlight ? 1 : 0.7,
        }}
      />
      <CardContent sx={{ flex: 1, display: 'flex', flexDirection: 'column', justifyContent: 'space-between' }}>
        <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={1.5}>
          <Box sx={{ minWidth: 0 }}>
            <Typography variant="body2" color="text.secondary" sx={{ fontWeight: 600 }}>
              {props.title}
            </Typography>
            <Typography
              variant="h4"
              sx={{
                fontWeight: 800,
                mt: 0.75,
                fontVariantNumeric: 'tabular-nums',
                lineHeight: 1.15,
              }}
            >
              {props.value.toLocaleString('vi-VN')}
            </Typography>
          </Box>
          <Box
            sx={{
              width: 44,
              height: 44,
              borderRadius: 2.5,
              bgcolor: alpha(props.accentColor, theme.palette.mode === 'dark' ? 0.2 : 0.11),
              color: props.accentColor,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              flexShrink: 0,
            }}
          >
            {props.icon}
          </Box>
        </Stack>

        <Stack
          direction="row"
          justifyContent="space-between"
          alignItems="center"
          spacing={1}
          sx={{ mt: 1.75 }}
        >
          <Typography variant="caption" color="text.secondary" sx={{ lineHeight: 1.4 }}>
            {props.subtitle}
          </Typography>
          <ArrowForwardRoundedIcon
            className="kpi-arrow"
            sx={{
              fontSize: 16,
              color: props.accentColor,
              opacity: 0.55,
              transition: 'transform 160ms ease, opacity 160ms ease',
              flexShrink: 0,
            }}
          />
        </Stack>
      </CardContent>
    </Card>
  );
}

function DashboardSkeleton() {
  return (
    <Box className="roadmate-fade-in">
      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 3 }}>
        <Box>
          <Skeleton variant="text" width={240} height={36} />
          <Skeleton variant="text" width={380} height={20} />
        </Box>
        <Skeleton variant="rounded" width={116} height={36} sx={{ borderRadius: 2 }} />
      </Stack>

      <Grid container spacing={2.5} sx={{ mb: 3 }}>
        {[0, 1, 2, 3].map((i) => (
          <Grid item xs={12} sm={6} lg={3} key={i}>
            <Card>
              <CardContent>
                <Stack direction="row" justifyContent="space-between">
                  <Box sx={{ flex: 1 }}>
                    <Skeleton variant="text" width="55%" height={20} />
                    <Skeleton variant="text" width="42%" height={42} sx={{ mt: 0.5 }} />
                    <Skeleton variant="text" width="85%" height={18} sx={{ mt: 1 }} />
                  </Box>
                  <Skeleton variant="rounded" width={44} height={44} sx={{ borderRadius: 2.5 }} />
                </Stack>
              </CardContent>
            </Card>
          </Grid>
        ))}
      </Grid>

      <Grid container spacing={2.5}>
        <Grid item xs={12} lg={7}>
          <Card>
            <CardHeader
              title={<Skeleton width={200} />}
              subheader={<Skeleton width={300} />}
            />
            <CardContent>
              <Skeleton variant="rounded" height={280} sx={{ borderRadius: 2 }} />
            </CardContent>
          </Card>
        </Grid>
        <Grid item xs={12} lg={5}>
          <Card>
            <CardHeader title={<Skeleton width={190} />} subheader={<Skeleton width={240} />} />
            <Divider />
            <CardContent>
              {[0, 1, 2, 3].map((i) => (
                <Skeleton key={i} variant="rounded" height={52} sx={{ mb: i < 3 ? 1.5 : 0, borderRadius: 2 }} />
              ))}
            </CardContent>
          </Card>
        </Grid>
      </Grid>
    </Box>
  );
}

export function Dashboard() {
  const theme = useTheme();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const [data, setData] = useState<AdminDashboardResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [lastUpdated, setLastUpdated] = useState<Date | null>(null);
  const hasLoadedRef = useRef(false);

  const loadDashboard = useCallback(
    async (isManual = false) => {
      if (isManual) {
        setRefreshing(true);
      } else if (!hasLoadedRef.current) {
        setLoading(true);
      }
      setError(null);
      const endBusy = beginGlobalBusy();
      try {
        const response = await dataProvider.getDashboard();
        hasLoadedRef.current = true;
        setData(response);
        setLastUpdated(new Date());
      } catch (err) {
        const message = err instanceof Error ? err.message : 'Không tải được dữ liệu dashboard.';
        setError(message);
        notify(message, { type: 'error' });
      } finally {
        endBusy();
        setLoading(false);
        setRefreshing(false);
      }
    },
    [dataProvider, notify]
  );

  useEffect(() => {
    void loadDashboard(false);
  }, [loadDashboard]);

  useEffect(() => {
    return subscribeGlobalRefresh(() => {
      void loadDashboard(true);
    });
  }, [loadDashboard]);

  if (loading && !data) {
    return (
      <>
        <Title title="Tổng quan hệ thống" />
        <DashboardSkeleton />
      </>
    );
  }

  if (error && !data) {
    return (
      <Box sx={{ py: 2 }}>
        <Title title="Tổng quan hệ thống" />
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void loadDashboard(true)}>
              Thử lại
            </Button>
          }
        >
          {error}
        </Alert>
      </Box>
    );
  }

  if (!data) return null;
  const { counts } = data;
  const isDark = theme.palette.mode === 'dark';
  const gridStroke = isDark ? 'rgba(148, 163, 184, 0.14)' : 'rgba(15, 23, 42, 0.08)';
  const axisColor = theme.palette.text.secondary;

  return (
    <Box className="roadmate-fade-in">
      <Title title="Tổng quan hệ thống" />

      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        justifyContent="space-between"
        alignItems={{ xs: 'flex-start', sm: 'center' }}
        spacing={1.5}
        sx={{ mb: 2.5 }}
      >
        <Box>
          <Typography variant="h5">Tổng quan RoadMate</Typography>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 0.25 }}>
            Giám sát người dùng, hành trình, nhóm đi phượt và cảnh báo an toàn SOS theo thời gian thực
          </Typography>
        </Box>
        <Stack direction="row" spacing={1.5} alignItems="center">
          {lastUpdated && (
            <Stack
              direction="row"
              spacing={0.5}
              alignItems="center"
              sx={{ color: 'text.secondary', display: { xs: 'none', md: 'flex' } }}
            >
              <AccessTimeRoundedIcon sx={{ fontSize: 15 }} />
              <Typography variant="caption" sx={{ fontVariantNumeric: 'tabular-nums' }}>
                Cập nhật lúc {lastUpdated.toLocaleTimeString('vi-VN')}
              </Typography>
            </Stack>
          )}
          <SpinningRefreshButton
            variant="button"
            size="medium"
            loading={refreshing}
            onRefresh={() => loadDashboard(true)}
            tooltip="Làm mới toàn bộ số liệu tổng quan"
          />
        </Stack>
      </Stack>

      {counts.criticalOpenAlerts > 0 && (
        <Alert
          severity="error"
          variant="filled"
          icon={
            <Box
              className="roadmate-pulse-dot"
              sx={{
                width: 10,
                height: 10,
                borderRadius: '50%',
                bgcolor: 'common.white',
                mt: 0.75,
              }}
            />
          }
          action={
            <Button
              component={RouterLink}
              to="/alerts"
              color="inherit"
              size="small"
              variant="outlined"
              sx={{
                borderColor: 'rgba(255,255,255,0.5)',
                color: 'common.white',
                '&:hover': { borderColor: 'common.white', bgcolor: 'rgba(255,255,255,0.12)' },
              }}
            >
              Kiểm tra ngay
            </Button>
          }
          sx={{ mb: 2.5, borderRadius: 3 }}
        >
          Hiện có <strong>{counts.criticalOpenAlerts} cảnh báo SOS / Tai nạn khẩn cấp</strong> đang mở cần quản trị viên theo dõi!
        </Alert>
      )}

      <Grid container spacing={2.5} sx={{ mb: 3 }}>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Người dùng"
            value={counts.totalUsers}
            subtitle={`${counts.activeUsers} hoạt động • ${counts.adminUsers} admin • ${counts.bannedUsers} bị khóa`}
            icon={<PeopleRoundedIcon />}
            accentColor={theme.palette.primary.main}
            to="/users"
          />
        </Grid>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Chuyến đi"
            value={counts.totalTrips}
            subtitle={`${counts.activeTrips} đang di chuyển • ${counts.publicTrips} công khai`}
            icon={<RouteRoundedIcon />}
            accentColor="#2563EB"
            to="/trips"
          />
        </Grid>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Nhóm đi phượt"
            value={counts.totalGroups}
            subtitle={`${counts.openGroups} đang mở/chạy • ${counts.publicGroups} công khai`}
            icon={<GroupsRoundedIcon />}
            accentColor="#059669"
            to="/groups"
          />
        </Grid>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Cảnh báo đang mở"
            value={counts.openAlerts}
            subtitle={`${counts.criticalOpenAlerts} SOS/Crash khẩn • ${counts.totalAlerts} tổng • ${counts.totalComments} bình luận`}
            icon={<WarningAmberRoundedIcon />}
            accentColor="#DC2626"
            to="/alerts"
            highlight={counts.openAlerts > 0}
          />
        </Grid>
      </Grid>

      <Grid container spacing={2.5}>
        <Grid item xs={12} lg={7}>
          <Card sx={{ height: '100%' }}>
            <CardHeader
              title="Hoạt động 7 ngày gần nhất"
              subheader="Xu hướng người dùng mới, chuyến đi được tạo và cảnh báo phát sinh"
            />
            <Divider />
            <CardContent sx={{ height: 330, pt: 2.5 }}>
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={data.last7Days} margin={{ top: 8, right: 12, left: -16, bottom: 0 }}>
                  <defs>
                    <linearGradient id="gradUsers" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor={theme.palette.primary.main} stopOpacity={0.28} />
                      <stop offset="95%" stopColor={theme.palette.primary.main} stopOpacity={0} />
                    </linearGradient>
                    <linearGradient id="gradTrips" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#2563EB" stopOpacity={0.24} />
                      <stop offset="95%" stopColor="#2563EB" stopOpacity={0} />
                    </linearGradient>
                    <linearGradient id="gradAlerts" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="#DC2626" stopOpacity={0.25} />
                      <stop offset="95%" stopColor="#DC2626" stopOpacity={0} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" stroke={gridStroke} vertical={false} />
                  <XAxis
                    dataKey="date"
                    tickFormatter={(v: string) => v.slice(5)}
                    stroke={axisColor}
                    tick={{ fontSize: 12, fill: axisColor }}
                    tickLine={false}
                    axisLine={false}
                  />
                  <YAxis
                    allowDecimals={false}
                    stroke={axisColor}
                    tick={{ fontSize: 12, fill: axisColor }}
                    tickLine={false}
                    axisLine={false}
                  />
                  <Tooltip
                    contentStyle={{
                      backgroundColor: theme.palette.background.paper,
                      border: `1px solid ${theme.palette.divider}`,
                      borderRadius: 12,
                      boxShadow: isDark
                        ? '0 10px 25px rgba(0,0,0,0.5)'
                        : '0 10px 25px rgba(15,23,42,0.1)',
                      fontSize: 13,
                    }}
                  />
                  <Legend wrapperStyle={{ fontSize: 12, paddingTop: 8 }} />
                  <Area
                    type="monotone"
                    dataKey="newUsers"
                    name="Người dùng mới"
                    stroke={theme.palette.primary.main}
                    fill="url(#gradUsers)"
                    strokeWidth={2.5}
                    dot={{ r: 3 }}
                    activeDot={{ r: 5 }}
                  />
                  <Area
                    type="monotone"
                    dataKey="tripsCreated"
                    name="Chuyến đi"
                    stroke="#2563EB"
                    fill="url(#gradTrips)"
                    strokeWidth={2.5}
                    dot={{ r: 3 }}
                    activeDot={{ r: 5 }}
                  />
                  <Area
                    type="monotone"
                    dataKey="alertsRaised"
                    name="Cảnh báo"
                    stroke="#DC2626"
                    fill="url(#gradAlerts)"
                    strokeWidth={2.5}
                    dot={{ r: 3 }}
                    activeDot={{ r: 5 }}
                  />
                </AreaChart>
              </ResponsiveContainer>
            </CardContent>
          </Card>
        </Grid>

        <Grid item xs={12} lg={5}>
          <Card sx={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
            <CardHeader
              title="Cảnh báo an toàn đang mở"
              subheader="SOS, tai nạn, đứng yên lâu hoặc mất tín hiệu"
              action={
                <Button
                  component={RouterLink}
                  to="/alerts"
                  size="small"
                  endIcon={<ArrowForwardRoundedIcon sx={{ fontSize: 15 }} />}
                >
                  Xem tất cả
                </Button>
              }
            />
            <Divider />
            <CardContent sx={{ p: 0, flex: 1 }}>
              {data.openAlerts.length === 0 ? (
                <Box
                  sx={{
                    py: 6,
                    px: 3,
                    textAlign: 'center',
                    display: 'flex',
                    flexDirection: 'column',
                    alignItems: 'center',
                    gap: 1,
                  }}
                >
                  <Box
                    sx={{
                      width: 48,
                      height: 48,
                      borderRadius: '50%',
                      bgcolor: alpha(theme.palette.success.main, 0.12),
                      color: 'success.main',
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'center',
                    }}
                  >
                    <VerifiedUserRoundedIcon />
                  </Box>
                  <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
                    Mọi hành trình đang an toàn
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    Không có cảnh báo SOS hay sự cố nào đang mở.
                  </Typography>
                </Box>
              ) : (
                <List disablePadding>
                  {data.openAlerts.map((alert, idx) => {
                    const isCritical = alert.type === 'sos' || alert.type === 'crash';
                    return (
                      <Box key={alert.id}>
                        {idx > 0 && <Divider />}
                        <ListItemButton
                          component={RouterLink}
                          to={`/alerts/${alert.id}/show`}
                          sx={{ py: 1.5, px: 2.25 }}
                        >
                          <ListItemText
                            primary={
                              <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
                                <Chip
                                  size="small"
                                  label={alert.type.toUpperCase()}
                                  color={isCritical ? 'error' : 'warning'}
                                  sx={{ height: 22, fontSize: 11 }}
                                />
                                <Typography variant="body2" sx={{ fontWeight: 700 }} noWrap>
                                  {alert.userName}
                                </Typography>
                                {alert.battery != null && (
                                  <Chip
                                    size="small"
                                    variant="outlined"
                                    label={`Pin ${alert.battery}%`}
                                    color={alert.battery <= 20 ? 'error' : 'default'}
                                    sx={{ height: 20, fontSize: 10.5 }}
                                  />
                                )}
                              </Stack>
                            }
                            secondary={
                              <MuiTooltip title={formatDateTime(alert.createdAt)}>
                                <Typography
                                  component="span"
                                  variant="caption"
                                  color="text.secondary"
                                  sx={{ display: 'block', mt: 0.4 }}
                                  noWrap
                                >
                                  {alert.tripTitle} • {formatRelativeTime(alert.createdAt)}
                                </Typography>
                              </MuiTooltip>
                            }
                          />
                          <MuiTooltip title="Mở vị trí trên Google Maps">
                            <IconButton
                              size="small"
                              component="a"
                              href={`https://maps.google.com/?q=${alert.lat},${alert.lng}`}
                              target="_blank"
                              rel="noreferrer"
                              onClick={(e) => e.stopPropagation()}
                              aria-label="Mở Google Maps"
                              sx={{ ml: 1, color: 'text.secondary' }}
                            >
                              <LocationOnRoundedIcon fontSize="small" />
                            </IconButton>
                          </MuiTooltip>
                        </ListItemButton>
                      </Box>
                    );
                  })}
                </List>
              )}
            </CardContent>
          </Card>
        </Grid>

        <Grid item xs={12}>
          <Card>
            <CardHeader
              title="Nhật ký quản trị gần đây"
              subheader="Lịch sử thao tác kiểm duyệt và thay đổi phân quyền mới nhất"
              action={
                <Button
                  component={RouterLink}
                  to="/audit-logs"
                  size="small"
                  endIcon={<ArrowForwardRoundedIcon sx={{ fontSize: 15 }} />}
                >
                  Xem toàn bộ nhật ký
                </Button>
              }
            />
            <Divider />
            <CardContent sx={{ p: 0 }}>
              {data.recentAuditLogs.length === 0 ? (
                <Box
                  sx={{
                    py: 5,
                    px: 3,
                    textAlign: 'center',
                    display: 'flex',
                    flexDirection: 'column',
                    alignItems: 'center',
                    gap: 1,
                  }}
                >
                  <HistoryRoundedIcon color="disabled" sx={{ fontSize: 32 }} />
                  <Typography variant="body2" color="text.secondary">
                    Chưa có thao tác quản trị nào được ghi nhận.
                  </Typography>
                </Box>
              ) : (
                <List disablePadding>
                  {data.recentAuditLogs.map((log, idx) => (
                    <Box key={log.id}>
                      {idx > 0 && <Divider />}
                      <ListItemButton
                        component={RouterLink}
                        to={`/audit-logs/${log.id}/show`}
                        sx={{ py: 1.5, px: 2.5 }}
                      >
                        <ListItemText
                          primary={
                            <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
                              <Chip
                                size="small"
                                label={log.action}
                                variant="outlined"
                                color="primary"
                                sx={{ height: 22, fontSize: 11 }}
                              />
                              <Chip
                                size="small"
                                label={log.targetType}
                                sx={{ height: 22, fontSize: 11 }}
                              />
                              <Typography variant="body2" sx={{ fontWeight: 600 }}>
                                {log.summary}
                              </Typography>
                            </Stack>
                          }
                          secondary={
                            <Stack direction="row" spacing={1} alignItems="center" sx={{ mt: 0.4 }}>
                              <Typography variant="caption" color="text.secondary">
                                {log.actorName || log.actorEmail || log.actorUserId}
                              </Typography>
                              <Typography variant="caption" color="text.disabled">
                                •
                              </Typography>
                              <MuiTooltip title={formatDateTime(log.createdAt)}>
                                <Typography variant="caption" color="text.secondary">
                                  {formatRelativeTime(log.createdAt)}
                                </Typography>
                              </MuiTooltip>
                            </Stack>
                          }
                        />
                      </ListItemButton>
                    </Box>
                  ))}
                </List>
              )}
            </CardContent>
          </Card>
        </Grid>
      </Grid>
    </Box>
  );
}
