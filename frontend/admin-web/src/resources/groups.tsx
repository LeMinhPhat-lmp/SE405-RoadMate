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
import { Button, Chip } from '@mui/material';
import LockIcon from '@mui/icons-material/Lock';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import RestoreFromTrashIcon from '@mui/icons-material/RestoreFromTrash';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminGroupSummary } from '../types/admin';
import { ReasonActionDialog } from '../components/ReasonActionDialog';

const groupFilters = [
  <SearchInput key="q" source="q" alwaysOn placeholder="Tìm tên nhóm, mã mời, trưởng nhóm..." />,
  <SelectInput
    key="status"
    source="status"
    label="Trạng thái"
    choices={[
      { id: 'open', name: 'Open' },
      { id: 'riding', name: 'Riding' },
      { id: 'closed', name: 'Closed' },
    ]}
  />,
  <SelectInput
    key="visibility"
    source="visibility"
    label="Hiển thị"
    choices={[
      { id: 'public', name: 'Public' },
      { id: 'private', name: 'Private' },
    ]}
  />,
  <BooleanInput key="includeDeleted" source="includeDeleted" label="Bao gồm đã xóa" />,
];

export function GroupList() {
  return (
    <List filters={groupFilters} sort={{ field: 'createdAt', order: 'DESC' }} perPage={25}>
      <Datagrid rowClick="show" bulkActionButtons={false}>
        <TextField source="name" label="Tên nhóm" />
        <TextField source="code" label="Mã nhóm" />
        <TextField source="leaderName" label="Trưởng nhóm" />
        <FunctionField<AdminGroupSummary>
          label="Trạng thái"
          sortBy="status"
          render={(r) => (
            <Chip
              size="small"
              label={r.isDeleted ? 'deleted' : r.status}
              color={r.isDeleted ? 'default' : r.status === 'riding' ? 'success' : r.status === 'open' ? 'primary' : 'default'}
              variant={r.status === 'riding' ? 'filled' : 'outlined'}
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
          render={(r) => `${r.memberCount}/${r.maxMembers}`}
        />
        <DateField source="departAt" label="Khởi hành" showTime emptyText="—" />
        <DateField source="createdAt" label="Ngày tạo" showTime />
      </Datagrid>
    </List>
  );
}

function GroupShowActions() {
  const record = useRecordContext<AdminGroupSummary>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [dialog, setDialog] = useState<'close' | 'delete' | null>(null);
  const [busy, setBusy] = useState(false);

  if (!record) return null;

  const handleClose = async (reason: string) => {
    setBusy(true);
    try {
      await dataProvider.closeGroup(record.id, reason);
      notify('Đã đóng nhóm.', { type: 'success' });
      setDialog(null);
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Đóng nhóm thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  const handleDelete = async (reason: string) => {
    setBusy(true);
    try {
      await dataProvider.deleteWithReason('groups', record.id, reason);
      notify('Đã xóa mềm nhóm.', { type: 'success' });
      setDialog(null);
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Xóa nhóm thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  const handleRestore = async () => {
    setBusy(true);
    try {
      await dataProvider.restoreGroup(record.id);
      notify('Đã khôi phục nhóm.', { type: 'success' });
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Khôi phục thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  return (
    <TopToolbar>
      {!record.isDeleted && record.status !== 'closed' && (
        <Button
          variant="outlined"
          color="warning"
          size="small"
          startIcon={<LockIcon />}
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
        open={dialog === 'close'}
        title={`Đóng nhóm "${record.name}"`}
        description="Nhóm sẽ chuyển sang trạng thái closed; thành viên mới không thể tham gia và không thể gửi tin nhắn mới."
        confirmLabel="Xác nhận đóng"
        confirmColor="warning"
        loading={busy}
        onClose={() => setDialog(null)}
        onConfirm={handleClose}
      />

      <ReasonActionDialog
        open={dialog === 'delete'}
        title={`Xóa mềm nhóm "${record.name}"`}
        description="Nhóm sẽ bị ẩn khỏi danh sách cộng đồng nhưng quản trị viên có thể khôi phục lại."
        confirmLabel="Xác nhận xóa"
        confirmColor="error"
        loading={busy}
        onClose={() => setDialog(null)}
        onConfirm={handleDelete}
      />
    </TopToolbar>
  );
}

export function GroupShow() {
  return (
    <Show actions={<GroupShowActions />}>
      <SimpleShowLayout>
        <TextField source="id" label="Group ID" />
        <TextField source="name" label="Tên nhóm" />
        <TextField source="code" label="Mã nhóm" />
        <TextField source="leaderName" label="Trưởng nhóm" />
        <TextField source="status" label="Trạng thái" />
        <TextField source="visibility" label="Hiển thị" />
        <FunctionField<AdminGroupSummary> label="Thành viên" render={(r) => `${r.memberCount} / ${r.maxMembers}`} />
        <TextField source="originName" label="Điểm xuất phát" emptyText="—" />
        <TextField source="destName" label="Điểm đến" emptyText="—" />
        <DateField source="departAt" label="Thời gian khởi hành" showTime emptyText="—" />
        <DateField source="createdAt" label="Ngày tạo" showTime />
      </SimpleShowLayout>
    </Show>
  );
}
