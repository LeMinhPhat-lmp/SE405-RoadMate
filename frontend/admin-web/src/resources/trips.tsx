import { useState } from 'react';
import {
  BooleanInput,
  Datagrid,
  FunctionField,
  List,
  NumberField,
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
  Card,
  CardContent,
  Chip,
  CircularProgress,
  Grid,
  Stack,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import VisibilityOffRoundedIcon from '@mui/icons-material/VisibilityOffRounded';
import DeleteOutlineRoundedIcon from '@mui/icons-material/DeleteOutlineRounded';
import RestoreFromTrashRoundedIcon from '@mui/icons-material/RestoreFromTrashRounded';
import RouteRoundedIcon from '@mui/icons-material/RouteRounded';
import StraightenRoundedIcon from '@mui/icons-material/StraightenRounded';
import ThumbUpOffAltRoundedIcon from '@mui/icons-material/ThumbUpOffAltRounded';
import ChatBubbleOutlineRoundedIcon from '@mui/icons-material/ChatBubbleOutlineRounded';
import EastRoundedIcon from '@mui/icons-material/EastRounded';
import PersonRoundedIcon from '@mui/icons-material/PersonRounded';
import ScheduleRoundedIcon from '@mui/icons-material/ScheduleRounded';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminTripSummary } from '../types/admin';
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
} from '../components/UiPrimitives';

const tripFilters = [
  <SearchInput
    key="q"
    source="q"
    alwaysOn
    placeholder="Tìm tiêu đề, điểm đi/đến, chủ chuyến..."
    sx={{ minWidth: { xs: '100%', sm: 260 } }}
  />,
  <SelectInput
    key="status"
    source="status"
    label="Trạng thái"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'draft', name: 'Draft' },
      { id: 'active', name: 'Active' },
      { id: 'finished', name: 'Finished' },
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
      { id: 'private', name: 'Private' },
      { id: 'public', name: 'Public' },
      { id: 'linkOnly', name: 'Link Only' },
    ]}
    sx={{ minWidth: 145 }}
  />,
  <BooleanInput key="includeDeleted" source="includeDeleted" label="Bao gồm đã xóa" />,
];

export function TripList() {
  const emptyState = (
    <ListEmptyState
      title="Chưa có chuyến đi"
      subtitle="Không có chuyến đi nào khớp với điều kiện tìm kiếm hiện tại."
      icon={<RouteRoundedIcon />}
    />
  );

  return (
    <List
      title="Chuyến đi"
      filters={tripFilters}
      actions={<ListToolbarActions hasOptionalFilters />}
      empty={emptyState}
      sort={{ field: 'createdAt', order: 'DESC' }}
      perPage={25}
    >
      <Datagrid rowClick="show" bulkActionButtons={false} empty={emptyState}>
        <TextField source="title" label="Tên chuyến đi" sx={{ fontWeight: 600 }} />
        <FunctionField<AdminTripSummary>
          label="Người tạo"
          sortBy="ownerName"
          render={(r) => <UserIdentityCell name={r.ownerName} subtitle={r.ownerEmail} size={28} />}
        />
        <FunctionField<AdminTripSummary>
          label="Trạng thái"
          sortBy="status"
          render={(r) => (
            <Chip
              size="small"
              label={r.isDeleted ? 'deleted' : r.status}
              color={r.isDeleted ? 'default' : r.status === 'active' ? 'success' : 'primary'}
              variant={r.status === 'active' && !r.isDeleted ? 'filled' : 'outlined'}
            />
          )}
        />
        <FunctionField<AdminTripSummary>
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
        <FunctionField<AdminTripSummary>
          label="Tuyến đường"
          render={(r) => (
            <Stack direction="row" spacing={0.5} alignItems="center" sx={{ maxWidth: 260 }}>
              <Typography variant="body2" noWrap>
                {r.originName}
              </Typography>
              <EastRoundedIcon sx={{ fontSize: 14, color: 'text.disabled', flexShrink: 0 }} />
              <Typography variant="body2" noWrap>
                {r.destName}
              </Typography>
            </Stack>
          )}
        />
        <FunctionField<AdminTripSummary>
          label="Quãng đường"
          sortBy="distanceKm"
          render={(r) => (
            <Typography variant="body2" sx={{ fontWeight: 600, fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' }}>
              {r.distanceKm.toFixed(1)} km
            </Typography>
          )}
        />
        <NumberField source="likeCount" label="Thích" />
        <NumberField source="commentCount" label="Bình luận" />
        <FunctionField<AdminTripSummary>
          label="Ngày tạo"
          sortBy="createdAt"
          render={(r) => <RelativeTimeText value={r.createdAt} />}
        />
      </Datagrid>
    </List>
  );
}

function TripShowContent() {
  const theme = useTheme();
  const record = useRecordContext<AdminTripSummary>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [dialog, setDialog] = useState<'unpublish' | 'delete' | null>(null);
  const [busyAction, setBusyAction] = useState<'unpublish' | 'delete' | 'restore' | null>(null);

  if (!record) return null;
  const busy = busyAction !== null;

  const handleUnpublish = async (reason: string) => {
    setBusyAction('unpublish');
    try {
      await dataProvider.unpublishTrip(record.id, reason);
      notify('Đã ẩn chuyến đi về chế độ riêng tư.', { type: 'success' });
      setDialog(null);
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Thao tác thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const handleDelete = async (reason: string) => {
    setBusyAction('delete');
    try {
      await dataProvider.deleteWithReason('trips', record.id, reason);
      notify('Đã xóa mềm chuyến đi.', { type: 'success' });
      setDialog(null);
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Xóa chuyến đi thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const handleRestore = async () => {
    setBusyAction('restore');
    try {
      await dataProvider.restoreTrip(record.id);
      notify('Đã khôi phục chuyến đi.', { type: 'success' });
      refresh();
      emitGlobalRefresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Khôi phục thất bại.', { type: 'error' });
    } finally {
      setBusyAction(null);
    }
  };

  const metrics = [
    {
      label: 'Quãng đường',
      value: `${record.distanceKm.toFixed(1)} km`,
      color: '#2563EB',
      icon: <StraightenRoundedIcon fontSize="small" />,
    },
    {
      label: 'Lượt thích',
      value: record.likeCount.toLocaleString('vi-VN'),
      color: theme.palette.secondary.main,
      icon: <ThumbUpOffAltRoundedIcon fontSize="small" />,
    },
    {
      label: 'Bình luận',
      value: record.commentCount.toLocaleString('vi-VN'),
      color: theme.palette.primary.main,
      icon: <ChatBubbleOutlineRoundedIcon fontSize="small" />,
    },
  ];

  return (
    <Box>
      <DetailPageHeader
        backTo="/trips"
        backLabel="Danh sách chuyến đi"
        icon={
          <Box
            sx={{
              width: 52,
              height: 52,
              borderRadius: 3,
              bgcolor: alpha('#2563EB', 0.12),
              color: '#2563EB',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              flexShrink: 0,
            }}
          >
            <RouteRoundedIcon sx={{ fontSize: 28 }} />
          </Box>
        }
        title={record.title}
        subtitle={
          <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
            <Typography variant="body2" color="text.secondary">
              {record.originName}
            </Typography>
            <EastRoundedIcon sx={{ fontSize: 15, color: 'text.disabled' }} />
            <Typography variant="body2" color="text.secondary">
              {record.destName}
            </Typography>
          </Stack>
        }
        badges={
          <>
            <Chip
              size="small"
              label={record.isDeleted ? 'Đã xóa mềm' : record.status}
              color={record.isDeleted ? 'default' : record.status === 'active' ? 'success' : 'primary'}
              variant={record.status === 'active' && !record.isDeleted ? 'filled' : 'outlined'}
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
            {!record.isDeleted && record.visibility !== 'private' && (
              <Button
                variant="outlined"
                color="warning"
                size="small"
                startIcon={<VisibilityOffRoundedIcon fontSize="small" />}
                onClick={() => setDialog('unpublish')}
                disabled={busy}
              >
                Ẩn khỏi công khai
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
          Chuyến đi này đang ở trạng thái <strong>xóa mềm</strong> và bị ẩn khỏi ứng dụng. Bạn có thể khôi phục bất kỳ lúc nào.
        </Alert>
      )}

      <Grid container spacing={2} sx={{ mb: 2.5 }}>
        {metrics.map((m) => (
          <Grid item xs={12} sm={4} key={m.label}>
            <Card>
              <CardContent sx={{ p: 2, '&:last-child': { pb: 2 } }}>
                <Stack direction="row" justifyContent="space-between" alignItems="center">
                  <Box>
                    <Typography variant="caption" color="text.secondary" sx={{ fontWeight: 600 }}>
                      {m.label}
                    </Typography>
                    <Typography variant="h5" sx={{ fontWeight: 800, mt: 0.25, fontVariantNumeric: 'tabular-nums' }}>
                      {m.value}
                    </Typography>
                  </Box>
                  <Box
                    sx={{
                      width: 38,
                      height: 38,
                      borderRadius: 2,
                      bgcolor: alpha(m.color, 0.12),
                      color: m.color,
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'center',
                    }}
                  >
                    {m.icon}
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
            title="Thông tin hành trình"
            subtitle="Chi tiết tuyến đường và chế độ hiển thị"
            icon={<RouteRoundedIcon fontSize="small" />}
          >
            <InfoRow label="Trip ID" value={<CopyableValue value={record.id} />} />
            <InfoRow label="Điểm xuất phát" value={record.originName} />
            <InfoRow label="Điểm đến" value={record.destName} />
            <InfoRow label="Quãng đường" value={`${record.distanceKm.toFixed(1)} km`} />
            <InfoRow label="Trạng thái" value={record.status} />
            <InfoRow label="Chế độ hiển thị" value={record.visibility} divider={false} />
          </InfoSectionCard>
        </Grid>

        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Người tạo & Thời gian"
            subtitle="Chủ sở hữu và mốc lịch trình"
            icon={<PersonRoundedIcon fontSize="small" />}
          >
            <InfoRow label="Người tạo" value={record.ownerName} />
            <InfoRow label="Email" value={<CopyableValue value={record.ownerEmail} mono={false} />} />
            <InfoRow label="Owner ID" value={<CopyableValue value={record.ownerId} />} />
            <InfoRow
              label="Thời gian bắt đầu"
              value={
                <Stack direction="row" spacing={0.5} alignItems="center" justifyContent="flex-end">
                  <ScheduleRoundedIcon sx={{ fontSize: 15, color: 'text.secondary' }} />
                  <Typography variant="body2" sx={{ fontWeight: 600 }}>
                    {formatDateTime(record.startTime)}
                  </Typography>
                </Stack>
              }
            />
            <InfoRow label="Thời gian kết thúc" value={formatDateTime(record.endTime)} />
            <InfoRow label="Ngày tạo" value={formatDateTime(record.createdAt)} divider={false} />
          </InfoSectionCard>
        </Grid>
      </Grid>

      <ReasonActionDialog
        open={dialog === 'unpublish'}
        title={`Ẩn chuyến đi "${record.title}"`}
        description="Chuyến đi sẽ chuyển sang chế độ riêng tư (private) và không còn xuất hiện trên bảng tin cộng đồng."
        confirmLabel="Xác nhận ẩn"
        confirmColor="warning"
        loading={busyAction === 'unpublish'}
        onClose={() => setDialog(null)}
        onConfirm={handleUnpublish}
      />

      <ReasonActionDialog
        open={dialog === 'delete'}
        title={`Xóa mềm chuyến đi "${record.title}"`}
        description="Chuyến đi sẽ bị ẩn khỏi hệ thống nhưng có thể khôi phục lại sau."
        confirmLabel="Xác nhận xóa"
        confirmColor="error"
        loading={busyAction === 'delete'}
        onClose={() => setDialog(null)}
        onConfirm={handleDelete}
      />
    </Box>
  );
}

export function TripShow() {
  return (
    <Show title="Chi tiết chuyến đi" actions={false}>
      <TripShowContent />
    </Show>
  );
}
