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
  useShowContext,
} from 'react-admin';
import {
  Alert,
  Avatar,
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  CircularProgress,
  Grid,
  Skeleton,
  Stack,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import BlockRoundedIcon from '@mui/icons-material/BlockRounded';
import CheckCircleOutlineRoundedIcon from '@mui/icons-material/CheckCircleOutlineRounded';
import AdminPanelSettingsRoundedIcon from '@mui/icons-material/AdminPanelSettingsRounded';
import PersonOutlineRoundedIcon from '@mui/icons-material/PersonOutlineRounded';
import BadgeRoundedIcon from '@mui/icons-material/BadgeRounded';
import DirectionsBikeRoundedIcon from '@mui/icons-material/DirectionsBikeRounded';
import RouteRoundedIcon from '@mui/icons-material/RouteRounded';
import GroupsRoundedIcon from '@mui/icons-material/GroupsRounded';
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded';
import CommentRoundedIcon from '@mui/icons-material/CommentRounded';
import PeopleRoundedIcon from '@mui/icons-material/PeopleRounded';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminUserDetail, AdminUserSummary } from '../types/admin';
import { ReasonActionDialog } from '../components/ReasonActionDialog';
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
  getNameInitials,
} from '../components/UiPrimitives';

const userFilters = [
  <SearchInput
    key="q"
    source="q"
    alwaysOn
    placeholder="Tìm tên, email, SĐT, UID..."
    sx={{ minWidth: { xs: '100%', sm: 260 } }}
  />,
  <SelectInput
    key="role"
    source="role"
    label="Vai trò"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'admin', name: 'Admin' },
      { id: 'user', name: 'User' },
    ]}
    sx={{ minWidth: 135 }}
  />,
  <SelectInput
    key="isBanned"
    source="isBanned"
    label="Trạng thái"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'false', name: 'Hoạt động' },
      { id: 'true', name: 'Đang bị khóa' },
    ]}
    sx={{ minWidth: 150 }}
  />,
  <BooleanInput key="includeDeleted" source="includeDeleted" label="Bao gồm đã xóa" />,
];

export function UserList() {
  const emptyState = (
    <ListEmptyState
      title="Chưa có người dùng"
      subtitle="Không có tài khoản nào phù hợp với từ khóa hoặc bộ lọc hiện tại."
      icon={<PeopleRoundedIcon />}
    />
  );

  return (
    <List
      title="Người dùng"
      filters={userFilters}
      actions={<ListToolbarActions hasOptionalFilters />}
      empty={emptyState}
      sort={{ field: 'createdAt', order: 'DESC' }}
      perPage={25}
    >
      <Datagrid rowClick="show" bulkActionButtons={false} empty={emptyState}>
        <FunctionField<AdminUserSummary>
          label="Người dùng"
          sortBy="name"
          render={(record) => (
            <UserIdentityCell name={record.name} subtitle={record.email || record.firebaseUid} />
          )}
        />
        <TextField source="phone" label="Số điện thoại" emptyText="—" />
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
        <FunctionField<AdminUserSummary>
          label="Ngày tạo"
          sortBy="createdAt"
          render={(record) => <RelativeTimeText value={record.createdAt} />}
        />
      </Datagrid>
    </List>
  );
}

type UserShowRecord = AdminUserSummary & Partial<AdminUserDetail>;

export function UserShowContent() {
  const theme = useTheme();
  const record = useRecordContext<UserShowRecord>();
  const { isFetching } = useShowContext<UserShowRecord>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [busyAction, setBusyAction] = useState<'role' | 'ban' | 'unban' | null>(null);
  const [banDialogOpen, setBanDialogOpen] = useState(false);

  if (!record) return null;

  const busy = busyAction !== null;
  const isDetailLoading = isFetching && typeof record.tripCount !== 'number';

  const handleToggleRole = async () => {
    const nextRole = record.role === 'admin' ? 'user' : 'admin';
    setBusyAction('role');
    try {
      await dataProvider.updateUserRole(record.id, nextRole);
      notify(nextRole === 'admin' ? 'Đã nâng quyền quản trị viên.' : 'Đã hạ quyền về người dùng.', {
        type: 'success',
      });
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Đổi vai trò thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const handleBan = async (reason: string) => {
    setBusyAction('ban');
    try {
      await dataProvider.banUser(record.id, reason);
      notify('Đã khóa tài khoản người dùng.', { type: 'success' });
      setBanDialogOpen(false);
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Khóa tài khoản thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const handleUnban = async () => {
    setBusyAction('unban');
    try {
      await dataProvider.unbanUser(record.id);
      notify('Đã mở khóa tài khoản.', { type: 'success' });
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Mở khóa tài khoản thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const stats = [
    { label: 'Chuyến đi', value: record.tripCount, color: '#2563EB', icon: <RouteRoundedIcon fontSize="small" /> },
    { label: 'Nhóm tham gia', value: record.groupCount, color: '#059669', icon: <GroupsRoundedIcon fontSize="small" /> },
    { label: 'Cảnh báo SOS', value: record.alertCount, color: '#DC2626', icon: <WarningAmberRoundedIcon fontSize="small" /> },
    { label: 'Bình luận', value: record.commentCount, color: theme.palette.primary.main, icon: <CommentRoundedIcon fontSize="small" /> },
  ];

  return (
    <Box>
      <DetailPageHeader
        backTo="/users"
        backLabel="Danh sách người dùng"
        icon={
          <Avatar
            src={record.avatarUrl ?? undefined}
            sx={{
              width: 56,
              height: 56,
              fontSize: 20,
              fontWeight: 700,
              bgcolor: 'primary.main',
              color: 'common.white',
            }}
          >
            {getNameInitials(record.name)}
          </Avatar>
        }
        title={record.name}
        subtitle={
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
            <Typography variant="body2" color="text.secondary">
              {record.email || 'Chưa cập nhật email'}
            </Typography>
            {record.phone && (
              <>
                <Typography variant="body2" color="text.disabled">
                  •
                </Typography>
                <Typography variant="body2" color="text.secondary">
                  {record.phone}
                </Typography>
              </>
            )}
          </Stack>
        }
        badges={
          <>
            <Chip
              size="small"
              label={record.role === 'admin' ? 'ADMIN' : 'USER'}
              color={record.role === 'admin' ? 'primary' : 'default'}
              variant={record.role === 'admin' ? 'filled' : 'outlined'}
            />
            {record.isDeleted ? (
              <Chip size="small" label="Đã xóa" />
            ) : record.isBanned ? (
              <Chip size="small" label="Đang bị khóa" color="error" />
            ) : (
              <Chip size="small" label="Đang hoạt động" color="success" variant="outlined" />
            )}
          </>
        }
        actions={
          <>
            <Button
              variant="outlined"
              size="small"
              startIcon={
                busyAction === 'role' ? (
                  <CircularProgress size={15} color="inherit" />
                ) : record.role === 'admin' ? (
                  <PersonOutlineRoundedIcon fontSize="small" />
                ) : (
                  <AdminPanelSettingsRoundedIcon fontSize="small" />
                )
              }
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
                startIcon={
                  busyAction === 'unban' ? (
                    <CircularProgress size={15} color="inherit" />
                  ) : (
                    <CheckCircleOutlineRoundedIcon fontSize="small" />
                  )
                }
                onClick={() => void handleUnban()}
                disabled={busy}
              >
                Mở khóa tài khoản
              </Button>
            ) : (
              <Button
                variant="contained"
                color="error"
                size="small"
                startIcon={<BlockRoundedIcon fontSize="small" />}
                onClick={() => setBanDialogOpen(true)}
                disabled={busy || record.role === 'admin'}
              >
                Khóa tài khoản
              </Button>
            )}
          </>
        }
      />

      {record.isBanned && (
        <Alert severity="error" variant="outlined" sx={{ mb: 2.5 }}>
          Tài khoản đang bị khóa từ <strong>{formatDateTime(record.bannedAt)}</strong>.
          {record.banReason ? ` Lý do: ${record.banReason}` : ''}
        </Alert>
      )}

      <Grid container spacing={2} sx={{ mb: 2.5 }}>
        {stats.map((item) => (
          <Grid item xs={6} sm={3} key={item.label}>
            <Card>
              <CardContent sx={{ p: 2, '&:last-child': { pb: 2 } }}>
                <Stack direction="row" justifyContent="space-between" alignItems="center">
                  <Box>
                    <Typography variant="caption" color="text.secondary" sx={{ fontWeight: 600 }}>
                      {item.label}
                    </Typography>
                    <Typography variant="h5" sx={{ fontWeight: 800, mt: 0.25, fontVariantNumeric: 'tabular-nums' }}>
                      {typeof item.value === 'number' ? (
                        item.value.toLocaleString('vi-VN')
                      ) : isFetching ? (
                        <Skeleton variant="text" width={40} />
                      ) : (
                        '—'
                      )}
                    </Typography>
                  </Box>
                  <Box
                    sx={{
                      width: 36,
                      height: 36,
                      borderRadius: 2,
                      bgcolor: alpha(item.color, 0.12),
                      color: item.color,
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'center',
                    }}
                  >
                    {item.icon}
                  </Box>
                </Stack>
              </CardContent>
            </Card>
          </Grid>
        ))}
      </Grid>

      <Grid container spacing={2.5}>
        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Thông tin tài khoản"
            subtitle="Định danh hệ thống và mốc thời gian"
            icon={<BadgeRoundedIcon fontSize="small" />}
          >
            <InfoRow label="ID nội bộ" value={<CopyableValue value={record.id} />} />
            <InfoRow label="Firebase UID" value={<CopyableValue value={record.firebaseUid} />} />
            <InfoRow label="Email" value={<CopyableValue value={record.email} mono={false} />} />
            <InfoRow label="Số điện thoại" value={record.phone || '—'} />
            <InfoRow label="Ngày tạo" value={formatDateTime(record.createdAt)} />
            <InfoRow label="Cập nhật gần nhất" value={formatDateTime(record.updatedAt)} divider={false} />
          </InfoSectionCard>
        </Grid>

        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Phương tiện & Kiểm duyệt"
            subtitle="Thông tin xe đăng ký và trạng thái bảo mật"
            icon={<DirectionsBikeRoundedIcon fontSize="small" />}
          >
            <InfoRow
              label="Loại xe"
              value={isDetailLoading ? <Skeleton variant="text" width={96} /> : record.vehicleType || 'Chưa cập nhật'}
            />
            <InfoRow
              label="Biển số xe"
              value={
                isDetailLoading ? (
                  <Skeleton variant="text" width={96} />
                ) : record.plateNumber ? (
                  <CopyableValue value={record.plateNumber} />
                ) : (
                  'Chưa cập nhật'
                )
              }
            />
            <InfoRow
              label="Trạng thái khóa"
              value={
                record.isBanned ? (
                  <Chip size="small" label="Đang bị khóa" color="error" />
                ) : (
                  <Chip size="small" label="Không bị khóa" color="success" variant="outlined" />
                )
              }
            />
            <InfoRow label="Thời điểm khóa" value={formatDateTime(record.bannedAt)} />
            <InfoRow
              label="Người khóa"
              value={isDetailLoading ? <Skeleton variant="text" width={96} /> : record.bannedBy || '—'}
            />
            <InfoRow label="Lý do khóa" value={record.banReason || '—'} divider={false} />
          </InfoSectionCard>
        </Grid>
      </Grid>

      <ReasonActionDialog
        open={banDialogOpen}
        title={`Khóa tài khoản ${record.name}`}
        description="Người dùng sẽ bị chặn truy cập toàn bộ API RoadMate cho đến khi quản trị viên mở khóa."
        confirmLabel="Xác nhận khóa"
        loading={busyAction === 'ban'}
        onClose={() => setBanDialogOpen(false)}
        onConfirm={handleBan}
      />
    </Box>
  );
}

export function UserShow() {
  return (
    <Show title="Chi tiết người dùng" actions={false}>
      <UserShowContent />
    </Show>
  );
}
