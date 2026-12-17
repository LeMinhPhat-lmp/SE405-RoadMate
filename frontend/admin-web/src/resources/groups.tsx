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
  Grid,
  LinearProgress,
  Stack,
  Typography,
  alpha,
} from '@mui/material';
import LockRoundedIcon from '@mui/icons-material/LockRounded';
import DeleteOutlineRoundedIcon from '@mui/icons-material/DeleteOutlineRounded';
import RestoreFromTrashRoundedIcon from '@mui/icons-material/RestoreFromTrashRounded';
import GroupsRoundedIcon from '@mui/icons-material/GroupsRounded';
import RouteRoundedIcon from '@mui/icons-material/RouteRounded';
import EastRoundedIcon from '@mui/icons-material/EastRounded';
import BadgeRoundedIcon from '@mui/icons-material/BadgeRounded';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminGroupSummary } from '../types/admin';
import { ReasonActionDialog } from '../components/ReasonActionDialog';
import { emitGlobalRefresh } from '../lib/refreshBus';
import { MONO_FONT_FAMILY } from '../theme/roadmateTheme';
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

const groupFilters = [
  <SearchInput
    key="q"
    source="q"
    alwaysOn
    placeholder="Tìm tên nhóm, mã mời, trưởng nhóm..."
    sx={{ minWidth: { xs: '100%', sm: 260 } }}
  />,
  <SelectInput
    key="status"
    source="status"
    label="Trạng thái"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'open', name: 'Open' },
      { id: 'riding', name: 'Riding' },
      { id: 'closed', name: 'Closed' },
    ]}
    sx={{ minWidth: 140 }}
  />,
  <SelectInput
    key="visibility"
    source="visibility"
    label="Hiển thị"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'public', name: 'Public' },
      { id: 'private', name: 'Private' },
    ]}
    sx={{ minWidth: 140 }}
  />,
  <BooleanInput key="includeDeleted" source="includeDeleted" label="Bao gồm đã xóa" />,
];

export function GroupList() {
  const emptyState = (
    <ListEmptyState
      title="Chưa có nhóm đi phượt"
      subtitle="Không tìm thấy nhóm nào phù hợp với bộ lọc hiện tại."
      icon={<GroupsRoundedIcon />}
    />
  );

  return (
    <List
      title="Nhóm đi phượt"
      filters={groupFilters}
      actions={<ListToolbarActions hasOptionalFilters />}
      empty={emptyState}
      sort={{ field: 'createdAt', order: 'DESC' }}
      perPage={25}
    >
      <Datagrid rowClick="show" bulkActionButtons={false} empty={emptyState}>
        <TextField source="name" label="Tên nhóm" sx={{ fontWeight: 600 }} />
        <FunctionField<AdminGroupSummary>
          label="Mã mời"
          render={(r) => (
            <Chip
              size="small"
              label={r.code}
              variant="outlined"
              sx={{ fontFamily: MONO_FONT_FAMILY, fontSize: 12 }}
            />
          )}
        />
        <FunctionField<AdminGroupSummary>
          label="Trưởng nhóm"
          sortBy="leaderName"
          render={(r) => <UserIdentityCell name={r.leaderName} size={28} />}
        />
        <FunctionField<AdminGroupSummary>
          label="Trạng thái"
          sortBy="status"
          render={(r) => (
            <Chip
              size="small"
              label={r.isDeleted ? 'deleted' : r.status}
              color={
                r.isDeleted
                  ? 'default'
                  : r.status === 'riding'
                    ? 'success'
                    : r.status === 'open'
                      ? 'primary'
                      : 'default'
              }
              variant={r.status === 'riding' && !r.isDeleted ? 'filled' : 'outlined'}
            />
          )}
        />
        <FunctionField<AdminGroupSummary>
          label="Hiển thị"
          render={(r) => (
            <Chip
              size="small"
              label={r.visibility}
              color={r.visibility === 'public' ? 'secondary' : 'default'}
              variant="outlined"
            />
          )}
        />
        <FunctionField<AdminGroupSummary>
          label="Thành viên"
          render={(r) => {
            const pct = r.maxMembers > 0 ? Math.min(100, (r.memberCount / r.maxMembers) * 100) : 0;
            return (
              <Stack spacing={0.5} sx={{ minWidth: 92 }}>
                <Typography variant="caption" sx={{ fontWeight: 700, fontVariantNumeric: 'tabular-nums' }}>
                  {r.memberCount} / {r.maxMembers}
                </Typography>
                <LinearProgress
                  variant="determinate"
                  value={pct}
                  color={pct >= 100 ? 'warning' : 'primary'}
                  sx={{ height: 5, borderRadius: 3 }}
                />
              </Stack>
            );
          }}
        />
        <FunctionField<AdminGroupSummary>
          label="Khởi hành"
          sortBy="departAt"
          render={(r) => (
            <Typography variant="body2" color="text.secondary" sx={{ whiteSpace: 'nowrap' }}>
              {formatDateTime(r.departAt)}
            </Typography>
          )}
        />
        <FunctionField<AdminGroupSummary>
          label="Ngày tạo"
          sortBy="createdAt"
          render={(r) => <RelativeTimeText value={r.createdAt} />}
        />
      </Datagrid>
    </List>
  );
}

function GroupShowContent() {
  const record = useRecordContext<AdminGroupSummary>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [dialog, setDialog] = useState<'close' | 'delete' | null>(null);
  const [busyAction, setBusyAction] = useState<'close' | 'delete' | 'restore' | null>(null);

  if (!record) return null;
  const busy = busyAction !== null;
  const memberRatio =
    record.maxMembers > 0 ? Math.min(100, Math.round((record.memberCount / record.maxMembers) * 100)) : 0;

  const handleClose = async (reason: string) => {
    setBusyAction('close');
    try {
      await dataProvider.closeGroup(record.id, reason);
      notify('Đã đóng nhóm.', { type: 'success' });
      setDialog(null);
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Đóng nhóm thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const handleDelete = async (reason: string) => {
    setBusyAction('delete');
    try {
      await dataProvider.deleteWithReason('groups', record.id, reason);
      notify('Đã xóa mềm nhóm.', { type: 'success' });
      setDialog(null);
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Xóa nhóm thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const handleRestore = async () => {
    setBusyAction('restore');
    try {
      await dataProvider.restoreGroup(record.id);
      notify('Đã khôi phục nhóm.', { type: 'success' });
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Khôi phục thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  return (
    <Box>
      <DetailPageHeader
        backTo="/groups"
        backLabel="Danh sách nhóm đi phượt"
        icon={
          <Box
            sx={{
              width: 52,
              height: 52,
              borderRadius: 3,
              bgcolor: alpha('#059669', 0.12),
              color: '#059669',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              flexShrink: 0,
            }}
          >
            <GroupsRoundedIcon sx={{ fontSize: 28 }} />
          </Box>
        }
        title={record.name}
        subtitle={
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
            <Typography variant="body2" color="text.secondary">
              Trưởng nhóm: <strong>{record.leaderName}</strong>
            </Typography>
            <Typography variant="body2" color="text.disabled">
              •
            </Typography>
            <CopyableValue value={record.code} label="Sao chép mã nhóm" />
          </Stack>
        }
        badges={
          <>
            <Chip
              size="small"
              label={record.isDeleted ? 'Đã xóa mềm' : record.status}
              color={
                record.isDeleted
                  ? 'default'
                  : record.status === 'riding'
                    ? 'success'
                    : record.status === 'open'
                      ? 'primary'
                      : 'default'
              }
              variant={record.status === 'riding' && !record.isDeleted ? 'filled' : 'outlined'}
            />
            <Chip
              size="small"
              label={record.visibility}
              color={record.visibility === 'public' ? 'secondary' : 'default'}
              variant="outlined"
            />
          </>
        }
        actions={
          <>
            {!record.isDeleted && record.status !== 'closed' && (
              <Button
                variant="outlined"
                color="warning"
                size="small"
                startIcon={<LockRoundedIcon fontSize="small" />}
                onClick={() => setDialog('close')}
                disabled={busy}
              >
                Đóng nhóm
              </Button>
            )}
            {record.isDeleted ? (
              <Button
                variant="contained"
                color="success"
                size="small"
                startIcon={
                  busyAction === 'restore' ? (
                    <CircularProgress size={15} color="inherit" />
                  ) : (
                    <RestoreFromTrashRoundedIcon fontSize="small" />
                  )
                }
                onClick={() => void handleRestore()}
                disabled={busy}
              >
                Khôi phục
              </Button>
            ) : (
              <Button
                variant="contained"
                color="error"
                size="small"
                startIcon={<DeleteOutlineRoundedIcon fontSize="small" />}
                onClick={() => setDialog('delete')}
                disabled={busy}
              >
                Xóa mềm
              </Button>
            )}
          </>
        }
      />

      {record.isDeleted && (
        <Alert severity="warning" variant="outlined" sx={{ mb: 2.5 }}>
          Nhóm này hiện đang ở trạng thái <strong>xóa mềm</strong> và không hiển thị với người dùng.
        </Alert>
      )}

      <Grid container spacing={2.5}>
        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Thông tin nhóm"
            subtitle="Định danh, trưởng nhóm và sức chứa thành viên"
            icon={<BadgeRoundedIcon fontSize="small" />}
          >
            <InfoRow label="Group ID" value={<CopyableValue value={record.id} />} />
            <InfoRow label="Mã mời nhóm" value={<CopyableValue value={record.code} />} />
            <InfoRow label="Trưởng nhóm" value={record.leaderName} />
            <InfoRow label="Leader ID" value={<CopyableValue value={record.leaderId} />} />
            <InfoRow
              label="Sức chứa thành viên"
              value={
                <Stack spacing={0.75} sx={{ width: 170, ml: { sm: 'auto' } }}>
                  <Stack direction="row" justifyContent="space-between">
                    <Typography variant="body2" sx={{ fontWeight: 700 }}>
                      {record.memberCount} / {record.maxMembers} người
                    </Typography>
                    <Typography variant="caption" color="text.secondary">
                      {memberRatio}%
                    </Typography>
                  </Stack>
                  <LinearProgress
                    variant="determinate"
                    value={memberRatio}
                    color={memberRatio >= 100 ? 'warning' : 'success'}
                    sx={{ height: 7, borderRadius: 4 }}
                  />
                </Stack>
              }
              divider={false}
            />
          </InfoSectionCard>
        </Grid>

        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Lịch trình & Lộ trình"
            subtitle="Điểm tập kết, điểm đến và thời gian khởi hành"
            icon={<RouteRoundedIcon fontSize="small" />}
          >
            <InfoRow
              label="Lộ trình"
              value={
                record.originName || record.destName ? (
                  <Stack direction="row" spacing={0.75} alignItems="center" justifyContent="flex-end" flexWrap="wrap">
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>
                      {record.originName || '—'}
                    </Typography>
                    <EastRoundedIcon sx={{ fontSize: 15, color: 'text.disabled' }} />
                    <Typography variant="body2" sx={{ fontWeight: 600 }}>
                      {record.destName || '—'}
                    </Typography>
                  </Stack>
                ) : (
                  'Chưa thiết lập lộ trình'
                )
              }
            />
            <InfoRow label="Điểm xuất phát" value={record.originName || '—'} />
            <InfoRow label="Điểm đến" value={record.destName || '—'} />
            <InfoRow label="Thời gian khởi hành" value={formatDateTime(record.departAt)} />
            <InfoRow label="Ngày tạo" value={formatDateTime(record.createdAt)} divider={false} />
          </InfoSectionCard>
        </Grid>
      </Grid>

      <ReasonActionDialog
        open={dialog === 'close'}
        title={`Đóng nhóm "${record.name}"`}
        description="Nhóm sẽ chuyển sang trạng thái closed; thành viên mới không thể tham gia và không thể gửi tin nhắn mới."
        confirmLabel="Xác nhận đóng"
        confirmColor="warning"
        loading={busyAction === 'close'}
        onClose={() => setDialog(null)}
        onConfirm={handleClose}
      />

      <ReasonActionDialog
        open={dialog === 'delete'}
        title={`Xóa mềm nhóm "${record.name}"`}
        description="Nhóm sẽ bị ẩn khỏi danh sách cộng đồng nhưng quản trị viên có thể khôi phục lại."
        confirmLabel="Xác nhận xóa"
        confirmColor="error"
        loading={busyAction === 'delete'}
        onClose={() => setDialog(null)}
        onConfirm={handleDelete}
      />
    </Box>
  );
}

export function GroupShow() {
  return (
    <Show title="Chi tiết nhóm đi phượt" actions={false}>
      <GroupShowContent />
    </Show>
  );
}
