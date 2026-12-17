import { useState } from 'react';
import {
  BooleanInput,
  Datagrid,
  DateField,
  FunctionField,
  List,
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
import { Alert, Box, Button, Chip, Grid, Paper, Stack, Typography } from '@mui/material';
import BlockIcon from '@mui/icons-material/Block';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import AdminPanelSettingsIcon from '@mui/icons-material/AdminPanelSettings';
import PersonOutlineIcon from '@mui/icons-material/PersonOutline';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminUserDetail, AdminUserSummary } from '../types/admin';
import { ReasonActionDialog } from '../components/ReasonActionDialog';

const userFilters = [
  <SearchInput key="q" source="q" alwaysOn placeholder="Tìm tên, email, SĐT, UID..." />,
  <SelectInput
    key="role"
    source="role"
    label="Vai trò"
    choices={[
      { id: 'admin', name: 'Admin' },
      { id: 'user', name: 'User' },
    ]}
  />,
  <SelectInput
    key="isBanned"
    source="isBanned"
    label="Trạng thái khóa"
    choices={[
      { id: 'true', name: 'Đang bị khóa' },
      { id: 'false', name: 'Hoạt động' },
    ]}
  />,
  <BooleanInput key="includeDeleted" source="includeDeleted" label="Bao gồm đã xóa" />,
];

export function UserList() {
  return (
    <List filters={userFilters} sort={{ field: 'createdAt', order: 'DESC' }} perPage={25}>
      <Datagrid rowClick="show" bulkActionButtons={false}>
        <TextField source="name" label="Họ tên" />
        <TextField source="email" label="Email" emptyText="—" />
        <TextField source="phone" label="SĐT" emptyText="—" />
        <FunctionField<AdminUserSummary>
          label="Vai trò"
          sortBy="role"
          render={(record) => (
            <Chip
              size="small"
              label={record.role === 'admin' ? 'ADMIN' : 'USER'}
              color={record.role === 'admin' ? 'primary' : 'default'}
              variant={record.role === 'admin' ? 'filled' : 'outlined'}
            />
          )}
        />
        <FunctionField<AdminUserSummary>
          label="Trạng thái"
          sortBy="isBanned"
          render={(record) =>
            record.isDeleted ? (
              <Chip size="small" label="Đã xóa" color="default" />
            ) : record.isBanned ? (
              <Chip size="small" label="Bị khóa" color="error" />
            ) : (
              <Chip size="small" label="Hoạt động" color="success" variant="outlined" />
            )
          }
        />
        <DateField source="createdAt" label="Ngày tạo" showTime />
      </Datagrid>
    </List>
  );
}

function UserShowActions() {
  const record = useRecordContext<AdminUserDetail>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [busy, setBusy] = useState(false);
  const [banDialogOpen, setBanDialogOpen] = useState(false);

  if (!record) return null;

  const handleToggleRole = async () => {
    const nextRole = record.role === 'admin' ? 'user' : 'admin';
    setBusy(true);
    try {
      await dataProvider.updateUserRole(record.id, nextRole);
      notify(nextRole === 'admin' ? 'Đã nâng quyền quản trị viên.' : 'Đã hạ quyền về người dùng.', {
        type: 'success',
      });
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Đổi vai trò thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  const handleBan = async (reason: string) => {
    setBusy(true);
    try {
      await dataProvider.banUser(record.id, reason);
      notify('Đã khóa tài khoản người dùng.', { type: 'success' });
      setBanDialogOpen(false);
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Khóa tài khoản thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  const handleUnban = async () => {
    setBusy(true);
    try {
      await dataProvider.unbanUser(record.id);
      notify('Đã mở khóa tài khoản.', { type: 'success' });
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Mở khóa tài khoản thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  return (
    <TopToolbar>
      <Button
        variant="outlined"
        size="small"
        startIcon={record.role === 'admin' ? <PersonOutlineIcon /> : <AdminPanelSettingsIcon />}
        onClick={() => void handleToggleRole()}
        disabled={busy}
      >
        {record.role === 'admin' ? 'Hạ về User' : 'Cấp quyền Admin'}
      </Button>
      {record.isBanned ? (
        <Button
          variant="contained"
          color="success"
          size="small"
          startIcon={<CheckCircleOutlineIcon />}
          onClick={() => void handleUnban()}
          disabled={busy}
        >
          Mở khóa
        </Button>
      ) : (
        <Button
          variant="contained"
          color="error"
          size="small"
          startIcon={<BlockIcon />}
          onClick={() => setBanDialogOpen(true)}
          disabled={busy || record.role === 'admin'}
        >
          Khóa tài khoản
        </Button>
      )}

      <ReasonActionDialog
        open={banDialogOpen}
        title={`Khóa tài khoản ${record.name}`}
        description="Người dùng sẽ bị chặn truy cập toàn bộ API RoadMate cho đến khi quản trị viên mở khóa."
        confirmLabel="Xác nhận khóa"
        loading={busy}
        onClose={() => setBanDialogOpen(false)}
        onConfirm={handleBan}
      />
    </TopToolbar>
  );
}

function UserStatsHeader() {
  const record = useRecordContext<AdminUserDetail>();
  if (!record) return null;

  const stats = [
    { label: 'Chuyến đi', value: record.tripCount },
    { label: 'Nhóm tham gia', value: record.groupCount },
    { label: 'Cảnh báo', value: record.alertCount },
    { label: 'Bình luận', value: record.commentCount },
  ];

  return (
    <Box sx={{ mb: 2 }}>
      {record.isBanned && (
        <Alert severity="error" sx={{ mb: 2 }}>
          Tài khoản đang bị khóa từ {record.bannedAt ? new Date(record.bannedAt).toLocaleString() : '—'}.
          {record.banReason ? ` Lý do: ${record.banReason}` : ''}
        </Alert>
      )}
      <Grid container spacing={2}>
        {stats.map((item) => (
          <Grid item xs={6} sm={3} key={item.label}>
            <Paper variant="outlined" sx={{ p: 1.5, textAlign: 'center' }}>
              <Typography variant="h5" sx={{ fontWeight: 700 }}>
                {item.value}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                {item.label}
              </Typography>
            </Paper>
          </Grid>
        ))}
      </Grid>
    </Box>
  );
}

export function UserShow() {
  return (
    <Show actions={<UserShowActions />}>
      <SimpleShowLayout>
        <UserStatsHeader />
        <Stack direction="row" spacing={1}>
          <FunctionField<AdminUserDetail>
            label="Vai trò"
            render={(r) => (
              <Chip
                size="small"
                label={r.role.toUpperCase()}
                color={r.role === 'admin' ? 'primary' : 'default'}
              />
            )}
          />
        </Stack>
        <TextField source="id" label="ID nội bộ" />
        <TextField source="firebaseUid" label="Firebase UID" />
        <TextField source="name" label="Họ tên" />
        <TextField source="email" label="Email" emptyText="—" />
        <TextField source="phone" label="Số điện thoại" emptyText="—" />
        <TextField source="vehicleType" label="Loại xe" emptyText="—" />
        <TextField source="plateNumber" label="Biển số" emptyText="—" />
        <DateField source="createdAt" label="Ngày tạo" showTime />
        <DateField source="updatedAt" label="Cập nhật gần nhất" showTime emptyText="—" />
      </SimpleShowLayout>
    </Show>
  );
}
