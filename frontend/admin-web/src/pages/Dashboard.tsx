import { useCallback, useEffect, useState } from 'react';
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
  CircularProgress,
  Divider,
  Grid,
  IconButton,
  List,
  ListItem,
  ListItemText,
  Stack,
  Typography,
} from '@mui/material';
import RefreshIcon from '@mui/icons-material/Refresh';
import PeopleIcon from '@mui/icons-material/People';
import RouteIcon from '@mui/icons-material/Route';
import GroupsIcon from '@mui/icons-material/Groups';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import OpenInNewIcon from '@mui/icons-material/OpenInNew';
import {
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminDashboardResponse } from '../types/admin';

function KpiCard(props: {
  title: string;
  value: number;
  subtitle: string;
  icon: React.ReactNode;
  accentColor: string;
}) {
  return (
    <Card sx={{ height: '100%' }}>
      <CardContent>
        <Stack direction="row" justifyContent="space-between" alignItems="flex-start">
          <Box>
            <Typography variant="body2" color="text.secondary" sx={{ fontWeight: 600 }}>
              {props.title}
            </Typography>
            <Typography variant="h4" sx={{ fontWeight: 700, mt: 0.5, fontVariantNumeric: 'tabular-nums' }}>
              {props.value.toLocaleString()}
            </Typography>
            <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.75 }}>
              {props.subtitle}
            </Typography>
          </Box>
          <Box
            sx={{
              width: 42,
              height: 42,
              borderRadius: 2,
              bgcolor: `${props.accentColor}1A`,
              color: props.accentColor,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
            }}
          >
            {props.icon}
          </Box>
        </Stack>
      </CardContent>
    </Card>
  );
}

export function Dashboard() {
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const [data, setData] = useState<AdminDashboardResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadDashboard = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const response = await dataProvider.getDashboard();
      setData(response);
    } catch (err) {
      const message = err instanceof Error ? err.message : 'Không tải được dữ liệu dashboard.';
      setError(message);
      notify(message, { type: 'error' });
    } finally {
      setLoading(false);
    }
  }, [dataProvider, notify]);

  useEffect(() => {
    void loadDashboard();
  }, [loadDashboard]);

  if (loading && !data) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 10 }}>
        <Title title="Tổng quan" />
        <CircularProgress />
      </Box>
    );
  }

  if (error && !data) {
    return (
      <Box sx={{ p: 3 }}>
        <Title title="Tổng quan" />
        <Alert
          severity="error"
          action={
            <Button color="inherit" size="small" onClick={() => void loadDashboard()}>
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

  return (
    <Box sx={{ py: 2 }}>
      <Title title="Tổng quan hệ thống" />

      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 2.5 }}>
        <Box>
          <Typography variant="h5">Tổng quan RoadMate</Typography>
          <Typography variant="body2" color="text.secondary">
            Theo dõi người dùng, hành trình, nhóm đi phượt và cảnh báo an toàn SOS/Crash theo thời gian thực
          </Typography>
        </Box>
        <Button
          variant="outlined"
          startIcon={<RefreshIcon />}
          onClick={() => void loadDashboard()}
          disabled={loading}
        >
          Làm mới
        </Button>
      </Stack>

      <Grid container spacing={2.5} sx={{ mb: 3 }}>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Người dùng"
            value={counts.totalUsers}
            subtitle={`${counts.activeUsers} hoạt động • ${counts.adminUsers} admin • ${counts.bannedUsers} bị khóa`}
            icon={<PeopleIcon />}
            accentColor="#0F4C5C"
          />
        </Grid>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Chuyến đi"
            value={counts.totalTrips}
            subtitle={`${counts.activeTrips} đang di chuyển • ${counts.publicTrips} công khai`}
            icon={<RouteIcon />}
            accentColor="#2563EB"
          />
        </Grid>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Nhóm đi phượt"
            value={counts.totalGroups}
            subtitle={`${counts.openGroups} đang mở/chạy • ${counts.publicGroups} công khai`}
            icon={<GroupsIcon />}
            accentColor="#059669"
          />
        </Grid>
        <Grid item xs={12} sm={6} lg={3}>
          <KpiCard
            title="Cảnh báo đang mở"
            value={counts.openAlerts}
            subtitle={`${counts.criticalOpenAlerts} SOS/Crash khẩn • ${counts.totalAlerts} tổng • ${counts.totalComments} bình luận`}
            icon={<WarningAmberIcon />}
            accentColor="#DC2626"
          />
        </Grid>
      </Grid>

      <Grid container spacing={2.5}>
        <Grid item xs={12} lg={7}>
          <Card sx={{ height: '100%' }}>
            <CardHeader
              title="Hoạt động 7 ngày gần nhất"
              subheader="Người dùng mới, chuyến đi được tạo và cảnh báo phát sinh"
            />
            <CardContent sx={{ height: 320 }}>
              <ResponsiveContainer width="100%" height="100%">
                <LineChart data={data.last7Days} margin={{ top: 8, right: 16, left: -12, bottom: 0 }}>
                  <CartesianGrid strokeDasharray="3 3" opacity={0.3} />
                  <XAxis dataKey="date" tickFormatter={(v: string) => v.slice(5)} />
                  <YAxis allowDecimals={false} />
                  <Tooltip />
                  <Legend />
                  <Line type="monotone" dataKey="newUsers" name="Người dùng mới" stroke="#0F4C5C" strokeWidth={2.5} dot={{ r: 3 }} />
                  <Line type="monotone" dataKey="tripsCreated" name="Chuyến đi" stroke="#2563EB" strokeWidth={2.5} dot={{ r: 3 }} />
                  <Line type="monotone" dataKey="alertsRaised" name="Cảnh báo" stroke="#DC2626" strokeWidth={2.5} dot={{ r: 3 }} />
                </LineChart>
              </ResponsiveContainer>
            </CardContent>
          </Card>
        </Grid>

        <Grid item xs={12} lg={5}>
          <Card sx={{ height: '100%' }}>
            <CardHeader
              title="Cảnh báo an toàn đang mở"
              subheader="SOS, tai nạn, đứng yên lâu hoặc mất tín hiệu"
              action={
                <Button component={RouterLink} to="/alerts" size="small">
                  Xem tất cả
                </Button>
              }
            />
            <Divider />
            <CardContent sx={{ p: 0 }}>
              {data.openAlerts.length === 0 ? (
                <Box sx={{ p: 3, textAlign: 'center' }}>
                  <Typography variant="body2" color="text.secondary">
                    Không có cảnh báo nào đang mở.
                  </Typography>
                </Box>
              ) : (
                <List disablePadding>
                  {data.openAlerts.map((alert, idx) => (
                    <Box key={alert.id}>
                      {idx > 0 && <Divider />}
                      <ListItem
                        secondaryAction={
                          <IconButton
                            component={RouterLink}
                            to={`/alerts/${alert.id}/show`}
                            size="small"
                            aria-label="Xem chi tiết cảnh báo"
                          >
                            <OpenInNewIcon fontSize="small" />
                          </IconButton>
                        }
                      >
                        <ListItemText
                          primary={
                            <Stack direction="row" spacing={1} alignItems="center">
                              <Chip
                                size="small"
                                label={alert.type.toUpperCase()}
                                color={alert.type === 'sos' || alert.type === 'crash' ? 'error' : 'warning'}
                              />
                              <Typography variant="body2" sx={{ fontWeight: 600 }}>
                                {alert.userName}
                              </Typography>
                            </Stack>
                          }
                          secondary={`${alert.tripTitle} • ${new Date(alert.createdAt).toLocaleString()}`}
                        />
                      </ListItem>
                    </Box>
                  ))}
                </List>
              )}
            </CardContent>
          </Card>
        </Grid>

        <Grid item xs={12}>
          <Card>
            <CardHeader
              title="Nhật ký quản trị gần đây"
              action={
                <Button component={RouterLink} to="/audit-logs" size="small">
                  Xem toàn bộ nhật ký
                </Button>
              }
            />
            <Divider />
            <CardContent sx={{ p: 0 }}>
              {data.recentAuditLogs.length === 0 ? (
                <Box sx={{ p: 3, textAlign: 'center' }}>
                  <Typography variant="body2" color="text.secondary">
                    Chưa có thao tác quản trị nào được ghi nhận.
                  </Typography>
                </Box>
              ) : (
                <List disablePadding>
                  {data.recentAuditLogs.map((log, idx) => (
                    <Box key={log.id}>
                      {idx > 0 && <Divider />}
                      <ListItem>
                        <ListItemText
                          primary={
                            <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap">
                              <Chip size="small" label={log.action} variant="outlined" />
                              <Typography variant="body2" sx={{ fontWeight: 500 }}>
                                {log.summary}
                              </Typography>
                            </Stack>
                          }
                          secondary={`${log.actorName || log.actorUserId} • ${new Date(log.createdAt).toLocaleString()}`}
                        />
                      </ListItem>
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
