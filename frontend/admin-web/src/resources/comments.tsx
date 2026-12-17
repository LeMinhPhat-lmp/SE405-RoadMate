import { useState } from 'react';
import {
  BooleanInput,
  Datagrid,
  DateField,
  FunctionField,
  List,
  SearchInput,
  TextField,
  useDataProvider,
  useNotify,
  useRecordContext,
  useRefresh,
} from 'react-admin';
import { Button, Chip } from '@mui/material';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminCommentSummary } from '../types/admin';
import { ReasonActionDialog } from '../components/ReasonActionDialog';

const commentFilters = [
  <SearchInput key="q" source="q" alwaysOn placeholder="Tìm nội dung bình luận, tác giả..." />,
  <BooleanInput key="includeDeleted" source="includeDeleted" label="Bao gồm đã xóa" />,
];

function DeleteCommentAction() {
  const record = useRecordContext<AdminCommentSummary>();
  const dataProvider = useDataProvider<RoadMateAdminDataProvider>();
  const notify = useNotify();
  const refresh = useRefresh();
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);

  if (!record) return null;
  if (record.isDeleted) {
    return <Chip size="small" label="Đã xóa" />;
  }

  const handleConfirm = async (reason: string) => {
    setBusy(true);
    try {
      await dataProvider.deleteWithReason('comments', record.id, reason);
      notify('Đã xóa bình luận vi phạm.', { type: 'success' });
      setOpen(false);
      refresh();
    } catch (error) {
      notify(error instanceof Error ? error.message : 'Xóa bình luận thất bại.', { type: 'error' });
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <Button
        size="small"
        color="error"
        variant="outlined"
        startIcon={<DeleteOutlineIcon />}
        onClick={(e) => {
          e.stopPropagation();
          setOpen(true);
        }}
      >
        Xóa
      </Button>
      <ReasonActionDialog
        open={open}
        title="Xóa bình luận"
        description={`Xóa mềm bình luận của ${record.authorName} trong chuyến "${record.tripTitle}"?`}
        confirmLabel="Xác nhận xóa"
        loading={busy}
        onClose={() => setOpen(false)}
        onConfirm={handleConfirm}
      />
    </>
  );
}

export function CommentList() {
  return (
    <List filters={commentFilters} sort={{ field: 'createdAt', order: 'DESC' }} perPage={25}>
      <Datagrid bulkActionButtons={false}>
        <TextField source="authorName" label="Tác giả" />
        <TextField source="tripTitle" label="Chuyến đi" />
        <TextField source="content" label="Nội dung" />
        <DateField source="createdAt" label="Thời gian" showTime />
        <FunctionField<AdminCommentSummary> label="Kiểm duyệt" render={() => <DeleteCommentAction />} />
      </Datagrid>
    </List>
  );
}
