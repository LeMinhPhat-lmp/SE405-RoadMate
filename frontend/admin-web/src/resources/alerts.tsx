import { useState } from 'react';
import {
  BooleanInput,
  Datagrid,
  DateField,
  FunctionField,
  List,
  NumberField,
  SearchInput,
  SelectInput,
  Show,
  SimpleShowLayout,
  TextField,
  TopToolbar,
  useDataProvider,
  useNotify,
  useRecordContext,
  useRefresh,
} from 'react-admin';
import {
  Button,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Link,
  MenuItem,
  Stack,
  TextField as MuiTextField,
} from '@mui/material';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import LocationOnIcon from '@mui/icons-material/LocationOn';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminAlertSummary } from '../types/admin';

const alertFilters = [
  <SearchInput key="q" source="q" alwaysOn placeholder="Tìm người dùng, tên chuyến đi..." />,
  <BooleanInput key="openOnly" source="openOnly" label="Chỉ cảnh báo đang mở" />,
  <SelectInput
    key="type"
    source="type"
    label="Loại cảnh báo"
    choices={[
      { id: 'sos', name: 'SOS' },
      { id: 'crash', name: 'Crash (Tai nạn)' },
      { id: 'idle', name: 'Idle (Đứng yên lâu)' },
      { id: 'lateReturn', name: 'Về muộn' },
      { id: 'lostSignal', name: 'Mất tín hiệu' },
    ]}
  />,
  <SelectInput
    key="status"
    source="status"
    label="Trạng thái"
    choices={[
      { id: 'pending', name: 'Pending' },
      { id: 'sent', name: 'Sent' },
      { id: 'resolved', name: 'Resolved' },
      { id: 'cancelled', name: 'Cancelled' },
    ]}
  />,
];

function AlertTypeChip({ type }: { type: string }) {
  const color = type === 'sos' || type === 'crash' ? 'error' : 'warning';
  return <Chip size="small" label={type.toUpperCase()} color={color} />;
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
  return (
    <List filters={alertFilters} sort={{ field: 'createdAt', order: 'DESC' }} perPage={25}>
      <Datagrid rowClick="show" bulkActionButtons={false}>
        <FunctionField<AdminAlertSummary> label="Loại" sortBy="type" render={(r) => <AlertTypeChip type={r.type} />} />
        <FunctionField<AdminAlertSummary> label="Trạng thái" sortBy="status" render={(r) => <AlertStatusChip status={r.status} />} />
        <TextField source="userName" label="Người lái" />
        <TextField source="userPhone" label="SĐT" emptyText="—" />
        <TextField source="tripTitle" label="Chuyến đi" />
        <FunctionField<AdminAlertSummary>
          label="Vị trí"
          render={(r) => (
            <Link
              href={`https://maps.google.com/?q=${r.lat},${r.lng}`}
              target="_blank"
              rel="noreferrer"
              onClick={(e) => e.stopPropagation()}
            >
              {r.lat.toFixed(4)}, {r.lng.toFixed(4)}
            </Link>
          )}
        />
        <FunctionField<AdminAlertSummary> label="Pin" render={(r) => (r.battery != null ? `${r.battery}%` : '—')} />
        <TextField source="resolvedBy" label="Người đóng" emptyText="—" />
        <DateField source="createdAt" label="Thời điểm" showTime />
      </Datagrid>
    </List>
  );
}

function AlertShowActions() {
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

  const handleResolve = async () => {
    setBusy(true);
    try {
      await dataProvider.resolveAlert(record.id, status, note);
      notify('Đã đóng cảnh báo với quyền quản trị viên.', { type: 'success' });
      setOpen(false);
      setNote('');
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Đóng cảnh báo thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  return (
    <TopToolbar>
      <Button
        variant="outlined"
        size="small"
        startIcon={<LocationOnIcon />}
        component="a"
        href={`https://maps.google.com/?q=${record.lat},${record.lng}`}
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
          startIcon={<CheckCircleIcon />}
          onClick={() => setOpen(true)}
        >
          Đóng cảnh báo
        </Button>
      )}

      <Dialog open={open} onClose={() => !busy && setOpen(false)} fullWidth maxWidth="sm">
        <DialogTitle>Đóng cảnh báo an toàn</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            <MuiTextField
              select
              label="Trạng thái đóng"
              value={status}
              onChange={(e) => setStatus(e.target.value as 'resolved' | 'cancelled')}
              fullWidth
            >
              <MenuItem value="resolved">Resolved (Đã xử lý / Người dùng an toàn)</MenuItem>
              <MenuItem value="cancelled">Cancelled (Cảnh báo giả / Hủy)</MenuItem>
            </MuiTextField>
            <MuiTextField
              label="Ghi chú xử lý (tùy chọn)"
              multiline
              minRows={2}
              value={note}
              onChange={(e) => setNote(e.target.value)}
              fullWidth
              placeholder="Ví dụ: Đã gọi xác nhận người lái an toàn..."
            />
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button onClick={() => setOpen(false)} disabled={busy}>
            Hủy
          </Button>
          <Button variant="contained" color="success" onClick={() => void handleResolve()} disabled={busy}>
            Xác nhận đóng
          </Button>
        </DialogActions>
      </Dialog>
    </TopToolbar>
  );
}

export function AlertShow() {
  return (
    <Show actions={<AlertShowActions />}>
      <SimpleShowLayout>
        <FunctionField<AdminAlertSummary> label="Loại" render={(r) => <AlertTypeChip type={r.type} />} />
        <FunctionField<AdminAlertSummary> label="Trạng thái" render={(r) => <AlertStatusChip status={r.status} />} />
        <TextField source="id" label="Alert ID" />
        <TextField source="userName" label="Người lái" />
        <TextField source="userPhone" label="SĐT" emptyText="—" />
        <TextField source="tripTitle" label="Chuyến đi" />
        <NumberField source="lat" label="Latitude" />
        <NumberField source="lng" label="Longitude" />
        <NumberField source="battery" label="Pin (%)" emptyText="—" />
        <NumberField source="repeatCount" label="Số lần nhắc gửi" />
        <TextField source="simulation" label="Chế độ mô phỏng" emptyText="Không" />
        <TextField source="resolvedBy" label="Đóng bởi" emptyText="—" />
        <DateField source="resolvedAt" label="Thời điểm đóng" showTime emptyText="—" />
        <DateField source="createdAt" label="Thời điểm phát sinh" showTime />
      </SimpleShowLayout>
    </Show>
  );
}
