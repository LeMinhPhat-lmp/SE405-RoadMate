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
import { Button, Chip } from '@mui/material';
import VisibilityOffIcon from '@mui/icons-material/VisibilityOff';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import RestoreFromTrashIcon from '@mui/icons-material/RestoreFromTrash';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminTripSummary } from '../types/admin';
import { ReasonActionDialog } from '../components/ReasonActionDialog';

const tripFilters = [
  <SearchInput key="q" source="q" alwaysOn placeholder="Tìm tiêu đề, điểm đi/đến, chủ chuyến..." />,
  <SelectInput
    key="status"
    source="status"
    label="Trạng thái"
    choices={[
      { id: 'draft', name: 'Draft' },
      { id: 'active', name: 'Active' },
      { id: 'finished', name: 'Finished' },
    ]}
  />,
  <SelectInput
    key="visibility"
    source="visibility"
    label="Hiển thị"
    choices={[
      { id: 'private', name: 'Private' },
      { id: 'public', name: 'Public' },
      { id: 'linkOnly', name: 'Link Only' },
    ]}
  />,
  <BooleanInput key="includeDeleted" source="includeDeleted" label="Bao gồm đã xóa" />,
];

export function TripList() {
  return (
    <List filters={tripFilters} sort={{ field: 'createdAt', order: 'DESC' }} perPage={25}>
      <Datagrid rowClick="show" bulkActionButtons={false}>
        <TextField source="title" label="Tên chuyến đi" />
        <TextField source="ownerName" label="Người tạo" />
        <FunctionField<AdminTripSummary>
          label="Trạng thái"
          sortBy="status"
          render={(r) => (
            <Chip
              size="small"
              label={r.isDeleted ? 'deleted' : r.status}
              color={r.isDeleted ? 'default' : r.status === 'active' ? 'success' : 'primary'}
              variant={r.status === 'active' ? 'filled' : 'outlined'}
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
          render={(r) => `${r.originName} → ${r.destName}`}
        />
        <FunctionField<AdminTripSummary>
          label="Quãng đường"
          sortBy="distanceKm"
          render={(r) => `${r.distanceKm.toFixed(1)} km`}
        />
        <NumberField source="likeCount" label="Likes" />
        <NumberField source="commentCount" label="Bình luận" />
        <DateField source="createdAt" label="Ngày tạo" showTime />
      </Datagrid>
    </List>
  );
}

function TripShowActions() {
  const record = useRecordContext<AdminTripSummary>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [dialog, setDialog] = useState<'unpublish' | 'delete' | null>(null);
  const [busy, setBusy] = useState(false);

  if (!record) return null;

  const handleUnpublish = async (reason: string) => {
    setBusy(true);
    try {
      await dataProvider.unpublishTrip(record.id, reason);
      notify('Đã ẩn chuyến đi về chế độ riêng tư.', { type: 'success' });
      setDialog(null);
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Thao tác thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  const handleDelete = async (reason: string) => {
    setBusy(true);
    try {
      await dataProvider.deleteWithReason('trips', record.id, reason);
      notify('Đã xóa mềm chuyến đi.', { type: 'success' });
      setDialog(null);
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Xóa chuyến đi thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  const handleRestore = async () => {
    setBusy(true);
    try {
      await dataProvider.restoreTrip(record.id);
      notify('Đã khôi phục chuyến đi.', { type: 'success' });
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Khôi phục thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  return (
    <TopToolbar>
      {!record.isDeleted && record.visibility !== 'private' && (
        <Button
          variant="outlined"
          color="warning"
          size="small"
          startIcon={<VisibilityOffIcon />}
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
          startIcon={<RestoreFromTrashIcon />}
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
          startIcon={<DeleteOutlineIcon />}
          onClick={() => setDialog('delete')}
          disabled={busy}
        >
          Xóa mềm
        </Button>
      )}

      <ReasonActionDialog
        open={dialog === 'unpublish'}
        title={`Ẩn chuyến đi "${record.title}"`}
        description="Chuyến đi sẽ chuyển sang chế độ riêng tư (private) và không còn xuất hiện trên bảng tin cộng đồng."
        confirmLabel="Xác nhận ẩn"
        confirmColor="warning"
        loading={busy}
        onClose={() => setDialog(null)}
        onConfirm={handleUnpublish}
      />

      <ReasonActionDialog
        open={dialog === 'delete'}
        title={`Xóa mềm chuyến đi "${record.title}"`}
        description="Chuyến đi sẽ bị ẩn khỏi hệ thống nhưng có thể khôi phục lại sau."
        confirmLabel="Xác nhận xóa"
        confirmColor="error"
        loading={busy}
        onClose={() => setDialog(null)}
        onConfirm={handleDelete}
      />
    </TopToolbar>
  );
}

export function TripShow() {
  return (
    <Show actions={<TripShowActions />}>
      <SimpleShowLayout>
        <TextField source="id" label="Trip ID" />
        <TextField source="title" label="Tiêu đề" />
        <TextField source="ownerName" label="Người tạo" />
        <TextField source="ownerEmail" label="Email người tạo" emptyText="—" />
        <TextField source="status" label="Trạng thái" />
        <TextField source="visibility" label="Chế độ hiển thị" />
        <TextField source="originName" label="Điểm xuất phát" />
        <TextField source="destName" label="Điểm đến" />
        <NumberField source="distanceKm" label="Quãng đường (km)" />
        <NumberField source="likeCount" label="Lượt thích" />
        <NumberField source="commentCount" label="Lượt bình luận" />
        <DateField source="startTime" label="Bắt đầu" showTime emptyText="—" />
        <DateField source="endTime" label="Kết thúc" showTime emptyText="—" />
        <DateField source="createdAt" label="Ngày tạo" showTime />
      </SimpleShowLayout>
    </Show>
  );
}
