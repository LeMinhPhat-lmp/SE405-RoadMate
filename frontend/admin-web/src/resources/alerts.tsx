import { useState } from 'react';
import {
  BooleanInput,
  Datagrid,
  FunctionField,
  List,
  SearchInput,
  SelectInput,
  Show,
  TextField,
  useDataProvider,
  useNotify,
  useRecordContext,
  useRefresh,
} from 'react-admin';
import {
  Alert,
  Box,
  Button,
  Chip,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Grid,
  LinearProgress,
  Link,
  MenuItem,
  Stack,
  TextField as MuiTextField,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import CheckCircleRoundedIcon from '@mui/icons-material/CheckCircleRounded';
import LocationOnRoundedIcon from '@mui/icons-material/LocationOnRounded';
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded';
import BatteryChargingFullRoundedIcon from '@mui/icons-material/BatteryChargingFullRounded';
import PersonRoundedIcon from '@mui/icons-material/PersonRounded';
import ScheduleRoundedIcon from '@mui/icons-material/ScheduleRounded';
import OpenInNewRoundedIcon from '@mui/icons-material/OpenInNewRounded';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminAlertSummary } from '../types/admin';
import { emitGlobalRefresh } from '../lib/refreshBus';
import {
  CopyableValue,
  DetailPageHeader,
  InfoRow,
  InfoSectionCard,
  ListEmptyState,
  ListToolbarActions,
  RelativeTimeText,
  UserIdentityCell,
  formatDateTime,
} from '../components/UiPrimitives';

const alertFilters = [
  <SearchInput
    key="q"
    source="q"
    alwaysOn
    placeholder="Tìm người dùng, tên chuyến đi..."
    sx={{ minWidth: { xs: '100%', sm: 250 } }}
  />,
  <SelectInput
    key="type"
    source="type"
    label="Loại cảnh báo"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'sos', name: 'SOS' },
      { id: 'crash', name: 'Crash (Tai nạn)' },
      { id: 'idle', name: 'Idle (Đứng yên lâu)' },
      { id: 'lateReturn', name: 'Về muộn' },
      { id: 'lostSignal', name: 'Mất tín hiệu' },
    ]}
    sx={{ minWidth: 160 }}
  />,
  <SelectInput
    key="status"
    source="status"
    label="Trạng thái"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'pending', name: 'Pending' },
      { id: 'sent', name: 'Sent' },
      { id: 'resolved', name: 'Resolved' },
      { id: 'cancelled', name: 'Cancelled' },
    ]}
    sx={{ minWidth: 140 }}
  />,
  <BooleanInput key="openOnly" source="openOnly" label="Chỉ cảnh báo đang mở" />,
];

function AlertTypeChip({ type }: { type: string }) {
  const isCritical = type === 'sos' || type === 'crash';
  return (
    <Chip
      size="small"
      label={type.toUpperCase()}
      color={isCritical ? 'error' : 'warning'}
      icon={
        isCritical ? (
          <Box
            component="span"
            className="roadmate-pulse-dot"
            sx={{
              width: 7,
              height: 7,
              borderRadius: '50%',
              bgcolor: 'common.white',
              ml: '8px !important',
            }}
          />
        ) : undefined
      }
    />
  );
}

function AlertStatusChip({ status }: { status: string }) {
  const isOpen = status === 'pending' || status === 'sent';
  return (
    <Chip
      size="small"
      label={status}
      color={isOpen ? 'error' : status === 'resolved' ? 'success' : 'default'}
      variant={isOpen ? 'filled' : 'outlined'}
    />
  );
}

export function AlertList() {
  const emptyState = (
    <ListEmptyState
      title="Không có cảnh báo nào"
      subtitle="Mọi hành trình đang ổn định hoặc không có cảnh báo khớp với bộ lọc."
      icon={<WarningAmberRoundedIcon />}
    />
  );

  return (
    <List
      title="Cảnh báo SOS"
      filters={alertFilters}
      actions={<ListToolbarActions hasOptionalFilters />}
      empty={emptyState}
      sort={{ field: 'createdAt', order: 'DESC' }}
      perPage={25}
    >
      <Datagrid rowClick="show" bulkActionButtons={false} empty={emptyState}>
        <FunctionField<AdminAlertSummary>
          label="Loại"
          sortBy="type"
          render={(r) => <AlertTypeChip type={r.type} />}
        />
        <FunctionField<AdminAlertSummary>
          label="Trạng thái"
          sortBy="status"
          render={(r) => <AlertStatusChip status={r.status} />}
        />
        <FunctionField<AdminAlertSummary>
          label="Người lái"
          sortBy="userName"
          render={(r) => <UserIdentityCell name={r.userName} subtitle={r.userPhone} size={30} />}
        />
        <TextField source="tripTitle" label="Chuyến đi" />
        <FunctionField<AdminAlertSummary>
          label="Vị trí"
          render={(r) => (
            <Link
              href={`https://maps.google.com/?q=${r.lat},${r.lng}`}
              target="_blank"
              rel="noreferrer"
              onClick={(e) => e.stopPropagation()}
              sx={{ display: 'inline-flex', alignItems: 'center', gap: 0.4, fontWeight: 500 }}
            >
              <LocationOnRoundedIcon sx={{ fontSize: 15 }} />
              <span>
                {r.lat.toFixed(4)}, {r.lng.toFixed(4)}
              </span>
            </Link>
          )}
        />
        <FunctionField<AdminAlertSummary>
          label="Pin"
          render={(r) =>
            r.battery != null ? (
              <Chip
                size="small"
                variant="outlined"
                label={`${r.battery}%`}
                color={r.battery <= 20 ? 'error' : r.battery <= 40 ? 'warning' : 'default'}
              />
            ) : (
              '—'
            )
          }
        />
        <TextField source="resolvedBy" label="Người đóng" emptyText="—" />
        <FunctionField<AdminAlertSummary>
          label="Thời điểm"
          sortBy="createdAt"
          render={(r) => <RelativeTimeText value={r.createdAt} />}
        />
      </Datagrid>
    </List>
  );
}

function AlertShowContent() {
  const theme = useTheme();
  const record = useRecordContext<AdminAlertSummary>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [open, setOpen] = useState(false);
  const [status, setStatus] = useState<'resolved' | 'cancelled'>('resolved');
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);

  if (!record) return null;

  const isOpen = record.status === 'pending' || record.status === 'sent';
  const isCritical = record.type === 'sos' || record.type === 'crash';
  const accentColor = isCritical ? theme.palette.error.main : theme.palette.warning.main;
  const mapsUrl = `https://maps.google.com/?q=${record.lat},${record.lng}`;

  const handleResolve = async () => {
    setBusy(true);
    try {
      await dataProvider.resolveAlert(record.id, status, note);
      notify('Đã đóng cảnh báo với quyền quản trị viên.', { type: 'success' });
      setOpen(false);
      setNote('');
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Đóng cảnh báo thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  return (
    <Box>
      <DetailPageHeader
        backTo="/alerts"
        backLabel="Danh sách cảnh báo SOS"
        icon={
          <Box
            sx={{
              width: 52,
              height: 52,
              borderRadius: 3,
              bgcolor: alpha(accentColor, 0.14),
              color: accentColor,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              flexShrink: 0,
            }}
          >
            <WarningAmberRoundedIcon sx={{ fontSize: 28 }} />
          </Box>
        }
        title={`Cảnh báo ${record.type.toUpperCase()} — ${record.userName}`}
        subtitle={
          <Typography variant="body2" color="text.secondary">
            Chuyến đi: <strong>{record.tripTitle}</strong> • Phát sinh {formatDateTime(record.createdAt)}
          </Typography>
        }
        badges={
          <>
            <AlertTypeChip type={record.type} />
            <AlertStatusChip status={record.status} />
          </>
        }
        actions={
          <>
            <Button
              variant="outlined"
              size="small"
              startIcon={<LocationOnRoundedIcon fontSize="small" />}
              endIcon={<OpenInNewRoundedIcon sx={{ fontSize: 14 }} />}
              component="a"
              href={mapsUrl}
              target="_blank"
              rel="noreferrer"
            >
              Mở Google Maps
            </Button>
            {isOpen && (
              <Button
                variant="contained"
                color="success"
                size="small"
                startIcon={<CheckCircleRoundedIcon fontSize="small" />}
                onClick={() => setOpen(true)}
              >
                Đóng cảnh báo
              </Button>
            )}
          </>
        }
      />

      {isOpen && (
        <Alert severity={isCritical ? 'error' : 'warning'} variant="outlined" sx={{ mb: 2.5 }}>
          Cảnh báo này hiện đang <strong>{record.status}</strong> (đã nhắc gửi {record.repeatCount} lần). Hãy liên hệ người lái hoặc kiểm tra vị trí trước khi đóng cảnh báo.
        </Alert>
      )}

      <Grid container spacing={2.5}>
        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Vị trí & Thiết bị"
            subtitle="Tọa độ GPS cuối cùng và tình trạng pin"
            icon={<LocationOnRoundedIcon fontSize="small" />}
            action={
              <Button
                size="small"
                component="a"
                href={mapsUrl}
                target="_blank"
                rel="noreferrer"
                endIcon={<OpenInNewRoundedIcon sx={{ fontSize: 14 }} />}
              >
                Bản đồ
              </Button>
            }
          >
            <InfoRow
              label="Tọa độ (Lat, Lng)"
              value={<CopyableValue value={`${record.lat.toFixed(6)}, ${record.lng.toFixed(6)}`} />}
            />
            <InfoRow label="Vĩ độ (Latitude)" value={record.lat.toFixed(6)} />
            <InfoRow label="Kinh độ (Longitude)" value={record.lng.toFixed(6)} />
            <InfoRow
              label="Mức pin thiết bị"
              value={
                record.battery != null ? (
                  <Stack direction="row" spacing={1.25} alignItems="center" justifyContent="flex-end">
                    <BatteryChargingFullRoundedIcon
                      fontSize="small"
                      color={record.battery <= 20 ? 'error' : record.battery <= 40 ? 'warning' : 'success'}
                    />
                    <Box sx={{ width: 90 }}>
                      <LinearProgress
                        variant="determinate"
                        value={Math.min(100, Math.max(0, record.battery))}
                        color={record.battery <= 20 ? 'error' : record.battery <= 40 ? 'warning' : 'success'}
                        sx={{ height: 7, borderRadius: 4 }}
                      />
                    </Box>
                    <Typography variant="body2" sx={{ fontWeight: 700, minWidth: 36 }}>
                      {record.battery}%
                    </Typography>
                  </Stack>
                ) : (
                  'Không có dữ liệu'
                )
              }
            />
            <InfoRow label="Số lần nhắc gửi" value={`${record.repeatCount} lần`} />
            <InfoRow label="Chế độ mô phỏng" value={record.simulation || 'Không (Cảnh báo thực)'} divider={false} />
          </InfoSectionCard>
        </Grid>

        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Người lái & Trạng thái xử lý"
            subtitle="Thông tin liên hệ và lịch sử đóng cảnh báo"
            icon={<PersonRoundedIcon fontSize="small" />}
          >
            <InfoRow label="Alert ID" value={<CopyableValue value={record.id} />} />
            <InfoRow label="Người lái" value={record.userName} />
            <InfoRow
              label="Số điện thoại"
              value={record.userPhone ? <CopyableValue value={record.userPhone} /> : '—'}
            />
            <InfoRow label="Chuyến đi" value={record.tripTitle} />
            <InfoRow label="Thời điểm phát sinh" value={formatDateTime(record.createdAt)} />
            <InfoRow label="Người đóng" value={record.resolvedBy || 'Chưa đóng'} />
            <InfoRow
              label="Thời điểm đóng"
              value={
                <Stack direction="row" spacing={0.5} alignItems="center" justifyContent="flex-end">
                  <ScheduleRoundedIcon sx={{ fontSize: 15, color: 'text.secondary' }} />
                  <Typography variant="body2" sx={{ fontWeight: 600 }}>
                    {formatDateTime(record.resolvedAt)}
                  </Typography>
                </Stack>
              }
              divider={false}
            />
          </InfoSectionCard>
        </Grid>
      </Grid>

      <Dialog open={open} onClose={() => !busy && setOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>
          <Stack direction="row" spacing={1.5} alignItems="center">
            <Box
              sx={{
                width: 40,
                height: 40,
                borderRadius: 2.5,
                bgcolor: alpha(theme.palette.success.main, 0.14),
                color: 'success.main',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
              }}
            >
              <CheckCircleRoundedIcon />
            </Box>
            <Typography variant="h6" sx={{ fontWeight: 700 }}>
              Đóng cảnh báo an toàn
            </Typography>
          </Stack>
        </DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <MuiTextField
              select
              label="Trạng thái đóng"
              value={status}
              onChange={(e) => setStatus(e.target.value as 'resolved' | 'cancelled')}
              disabled={busy}
              fullWidth
            >
              <MenuItem value="resolved">Resolved (Đã xử lý / Người dùng an toàn)</MenuItem>
              <MenuItem value="cancelled">Cancelled (Cảnh báo giả / Hủy)</MenuItem>
            </MuiTextField>
            <MuiTextField
              label="Ghi chú xử lý (tùy chọn)"
              multiline
              minRows={3}
              value={note}
              onChange={(e) => setNote(e.target.value)}
              disabled={busy}
              fullWidth
              placeholder="Ví dụ: Đã gọi xác nhận người lái an toàn..."
            />
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5, gap: 1 }}>
          <Button onClick={() => setOpen(false)} disabled={busy} color="inherit">
            Hủy
          </Button>
          <Button
            variant="contained"
            color="success"
            onClick={() => void handleResolve()}
            disabled={busy}
            startIcon={busy ? <CircularProgress size={16} color="inherit" /> : undefined}
          >
            {busy ? 'Đang xử lý...' : 'Xác nhận đóng'}
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}

export function AlertShow() {
  return (
    <Show title="Chi tiết cảnh báo SOS" actions={false}>
      <AlertShowContent />
    </Show>
  );
}
