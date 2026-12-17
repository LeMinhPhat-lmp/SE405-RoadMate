import { useState } from 'react';
import {
  Datagrid,
  FunctionField,
  List,
  SearchInput,
  SelectInput,
  Show,
  TextField,
  useNotify,
  useRecordContext,
} from 'react-admin';
import { Link as RouterLink } from 'react-router-dom';
import {
  Box,
  Button,
  Chip,
  Grid,
  Stack,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import HistoryRoundedIcon from '@mui/icons-material/HistoryRounded';
import CodeRoundedIcon from '@mui/icons-material/CodeRounded';
import ContentCopyRoundedIcon from '@mui/icons-material/ContentCopyRounded';
import CheckRoundedIcon from '@mui/icons-material/CheckRounded';
import OpenInNewRoundedIcon from '@mui/icons-material/OpenInNewRounded';
import InfoOutlinedIcon from '@mui/icons-material/InfoOutlined';
import type { AdminAuditLogSummary } from '../types/admin';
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

const auditLogFilters = [
  <SearchInput
    key="q"
    source="q"
    alwaysOn
    placeholder="Tìm tóm tắt, hành động, targetId..."
    sx={{ minWidth: { xs: '100%', sm: 280 } }}
  />,
  <SelectInput
    key="targetType"
    source="targetType"
    label="Đối tượng"
    alwaysOn
    emptyText="Tất cả"
    choices={[
      { id: 'user', name: 'User' },
      { id: 'trip', name: 'Trip' },
      { id: 'group', name: 'Group' },
      { id: 'alert', name: 'Alert' },
      { id: 'comment', name: 'Comment' },
    ]}
    sx={{ minWidth: 150 }}
  />,
];

function formatMetadata(raw: string | null): string {
  if (!raw) return '—';
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

function getTargetRoute(targetType: string, targetId: string | null): string | null {
  if (!targetId) return null;
  const map: Record<string, string> = {
    user: `/users/${targetId}/show`,
    trip: `/trips/${targetId}/show`,
    group: `/groups/${targetId}/show`,
    alert: `/alerts/${targetId}/show`,
  };
  return map[targetType] ?? null;
}

export function AuditLogList() {
  const emptyState = (
    <ListEmptyState
      title="Chưa có nhật ký quản trị"
      subtitle="Các thao tác kiểm duyệt và thay đổi phân quyền sẽ được ghi lại tự động tại đây."
      icon={<HistoryRoundedIcon />}
    />
  );

  return (
    <List
      title="Nhật ký quản trị"
      filters={auditLogFilters}
      actions={<ListToolbarActions />}
      empty={emptyState}
      sort={{ field: 'createdAt', order: 'DESC' }}
      perPage={25}
    >
      <Datagrid rowClick="show" bulkActionButtons={false} empty={emptyState}>
        <FunctionField<AdminAuditLogSummary>
          label="Thời điểm"
          sortBy="createdAt"
          render={(r) => <RelativeTimeText value={r.createdAt} />}
        />
        <FunctionField<AdminAuditLogSummary>
          label="Quản trị viên"
          render={(r) => (
            <UserIdentityCell
              name={r.actorName || r.actorEmail || r.actorUserId}
              subtitle={r.actorName ? r.actorEmail : undefined}
              size={28}
            />
          )}
        />
        <FunctionField<AdminAuditLogSummary>
          label="Hành động"
          render={(r) => (
            <Chip
              size="small"
              label={r.action}
              variant="outlined"
              color="primary"
              sx={{ fontFamily: MONO_FONT_FAMILY, fontSize: 11.5 }}
            />
          )}
        />
        <FunctionField<AdminAuditLogSummary>
          label="Đối tượng"
          render={(r) => <Chip size="small" label={r.targetType} />}
        />
        <TextField source="summary" label="Mô tả" />
      </Datagrid>
    </List>
  );
}

function AuditLogShowContent() {
  const theme = useTheme();
  const record = useRecordContext<AdminAuditLogSummary>();
  const notify = useNotify();
  const [copiedJson, setCopiedJson] = useState(false);

  if (!record) return null;

  const formattedJson = formatMetadata(record.metadataJson);
  const targetRoute = getTargetRoute(record.targetType, record.targetId);

  const handleCopyJson = async () => {
    if (!record.metadataJson) return;
    try {
      await navigator.clipboard.writeText(formattedJson);
      setCopiedJson(true);
      notify('Đã sao chép Metadata JSON', { type: 'info' });
      window.setTimeout(() => setCopiedJson(false), 1500);
    } catch {
      notify('Không thể sao chép tự động.', { type: 'warning' });
    }
  };

  return (
    <Box>
      <DetailPageHeader
        backTo="/audit-logs"
        backLabel="Danh sách nhật ký quản trị"
        icon={
          <Box
            sx={{
              width: 52,
              height: 52,
              borderRadius: 3,
              bgcolor: alpha(theme.palette.primary.main, 0.12),
              color: 'primary.main',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              flexShrink: 0,
            }}
          >
            <HistoryRoundedIcon sx={{ fontSize: 28 }} />
          </Box>
        }
        title={record.summary}
        subtitle={
          <Typography variant="body2" color="text.secondary">
            Thực hiện bởi <strong>{record.actorName || record.actorEmail || record.actorUserId}</strong> •{' '}
            {formatDateTime(record.createdAt)}
          </Typography>
        }
        badges={
          <>
            <Chip
              size="small"
              label={record.action}
              color="primary"
              variant="outlined"
              sx={{ fontFamily: MONO_FONT_FAMILY }}
            />
            <Chip size="small" label={record.targetType} />
          </>
        }
        actions={
          targetRoute ? (
            <Button
              component={RouterLink}
              to={targetRoute}
              variant="outlined"
              size="small"
              endIcon={<OpenInNewRoundedIcon sx={{ fontSize: 15 }} />}
            >
              Mở đối tượng
            </Button>
          ) : undefined
        }
      />

      <Grid container spacing={2.5}>
        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Chi tiết sự kiện"
            subtitle="Thông tin người thao tác và đối tượng tác động"
            icon={<InfoOutlinedIcon fontSize="small" />}
          >
            <InfoRow label="Audit Log ID" value={<CopyableValue value={record.id} />} />
            <InfoRow label="Thời điểm" value={formatDateTime(record.createdAt)} />
            <InfoRow label="Quản trị viên" value={record.actorName || '—'} />
            <InfoRow label="Email" value={<CopyableValue value={record.actorEmail} mono={false} />} />
            <InfoRow label="Actor User ID" value={<CopyableValue value={record.actorUserId} />} />
            <InfoRow label="Hành động" value={record.action} />
            <InfoRow label="Loại đối tượng" value={record.targetType} />
            <InfoRow
              label="Target ID"
              value={
                <Stack direction="row" spacing={1} alignItems="center" justifyContent="flex-end">
                  <CopyableValue value={record.targetId} />
                </Stack>
              }
              divider={false}
            />
          </InfoSectionCard>
        </Grid>

        <Grid item xs={12} md={6}>
          <InfoSectionCard
            title="Metadata JSON"
            subtitle="Dữ liệu chi tiết đính kèm theo thao tác quản trị"
            icon={<CodeRoundedIcon fontSize="small" />}
            action={
              record.metadataJson ? (
                <Button
                  size="small"
                  variant="outlined"
                  startIcon={
                    copiedJson ? (
                      <CheckRoundedIcon fontSize="small" color="success" />
                    ) : (
                      <ContentCopyRoundedIcon fontSize="small" />
                    )
                  }
                  onClick={() => void handleCopyJson()}
                >
                  {copiedJson ? 'Đã chép' : 'Sao chép'}
                </Button>
              ) : undefined
            }
          >
            <Box
              component="pre"
              sx={{
                p: 2,
                borderRadius: 2.5,
                bgcolor:
                  theme.palette.mode === 'dark'
                    ? 'rgba(15, 23, 42, 0.7)'
                    : 'rgba(15, 23, 42, 0.04)',
                border: '1px solid',
                borderColor: 'divider',
                overflowX: 'auto',
                fontFamily: MONO_FONT_FAMILY,
                fontSize: 12.5,
                lineHeight: 1.65,
                m: 0,
                maxHeight: 380,
              }}
            >
              {formattedJson}
            </Box>
          </InfoSectionCard>
        </Grid>
      </Grid>
    </Box>
  );
}

export function AuditLogShow() {
  return (
    <Show title="Chi tiết nhật ký quản trị" actions={false}>
      <AuditLogShowContent />
    </Show>
  );
}
