import { useState } from 'react';
import {
  BooleanInput,
  Datagrid,
  FunctionField,
  List,
  SearchInput,
  useDataProvider,
  useNotify,
  useRecordContext,
  useRefresh,
} from 'react-admin';
import { Link as RouterLink } from 'react-router-dom';
import { Button, Chip, Link, Tooltip, Typography } from '@mui/material';
import DeleteOutlineRoundedIcon from '@mui/icons-material/DeleteOutlineRounded';
import CommentRoundedIcon from '@mui/icons-material/CommentRounded';
import type { RoadMateAdminDataProvider } from '../providers/dataProvider';
import type { AdminCommentSummary } from '../types/admin';
import { ReasonActionDialog } from '../components/ReasonActionDialog';
import { emitGlobalRefresh } from '../lib/refreshBus';
import {
  ListEmptyState,
  ListToolbarActions,
  RelativeTimeText,
  UserIdentityCell,
} from '../components/UiPrimitives';

const commentFilters = [
  <SearchInput
    key="q"
    source="q"
    alwaysOn
    placeholder="Tìm nội dung bình luận, tác giả..."
    sx={{ minWidth: { xs: '100%', sm: 280 } }}
  />,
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
    return <Chip size="small" label="Đã xóa" variant="outlined" />;
  }

  const handleConfirm = async (reason: string) => {
    setBusy(true);
    try {
      await dataProvider.deleteWithReason('comments', record.id, reason);
      notify('Đã xóa bình luận vi phạm.', { type: 'success' });
      setOpen(false);
      refresh();
      emitGlobalRefresh();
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
        startIcon={<DeleteOutlineRoundedIcon fontSize="small" />}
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
  const emptyState = (
    <ListEmptyState
      title="Chưa có bình luận"
      subtitle="Không tìm thấy bình luận nào khớp với từ khóa tìm kiếm."
      icon={<CommentRoundedIcon />}
    />
  );

  return (
    <List
      title="Bình luận"
      filters={commentFilters}
      actions={<ListToolbarActions hasOptionalFilters />}
      empty={emptyState}
      sort={{ field: 'createdAt', order: 'DESC' }}
      perPage={25}
    >
      <Datagrid bulkActionButtons={false} rowClick={false} empty={emptyState}>
        <FunctionField<AdminCommentSummary>
          label="Tác giả"
          sortBy="authorName"
          render={(r) => <UserIdentityCell name={r.authorName} size={28} />}
        />
        <FunctionField<AdminCommentSummary>
          label="Chuyến đi"
          render={(r) => (
            <Link
              component={RouterLink}
              to={`/trips/${r.tripId}/show`}
              underline="hover"
              sx={{ fontWeight: 600 }}
            >
              {r.tripTitle}
            </Link>
          )}
        />
        <FunctionField<AdminCommentSummary>
          label="Nội dung"
          render={(r) => (
            <Tooltip title={r.content}>
              <Typography
                variant="body2"
                sx={{
                  maxWidth: 420,
                  display: '-webkit-box',
                  WebkitLineClamp: 2,
                  WebkitBoxOrient: 'vertical',
                  overflow: 'hidden',
                  color: r.isDeleted ? 'text.disabled' : 'text.primary',
                  textDecoration: r.isDeleted ? 'line-through' : 'none',
                }}
              >
                {r.content}
              </Typography>
            </Tooltip>
          )}
        />
        <FunctionField<AdminCommentSummary>
          label="Thời gian"
          sortBy="createdAt"
          render={(r) => <RelativeTimeText value={r.createdAt} />}
        />
        <FunctionField<AdminCommentSummary>
          label="Kiểm duyệt"
          render={() => <DeleteCommentAction />}
        />
      </Datagrid>
    </List>
  );
}
