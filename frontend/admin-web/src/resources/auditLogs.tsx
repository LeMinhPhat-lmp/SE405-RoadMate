import {
  Datagrid,
  DateField,
  FunctionField,
  List,
  SearchInput,
  SelectInput,
  Show,
  SimpleShowLayout,
  TextField,
} from 'react-admin';
import { Box, Chip } from '@mui/material';
import type { AdminAuditLogSummary } from '../types/admin';

const auditLogFilters = [
  <SearchInput key="q" source="q" alwaysOn placeholder="Tìm tóm tắt, hành động, targetId..." />,
  <SelectInput
    key="targetType"
    source="targetType"
    label="Đối tượng"
    choices={[
      { id: 'user', name: 'User' },
      { id: 'trip', name: 'Trip' },
      { id: 'group', name: 'Group' },
      { id: 'alert', name: 'Alert' },
      { id: 'comment', name: 'Comment' },
    ]}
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

export function AuditLogList() {
  return (
    <List filters={auditLogFilters} sort={{ field: 'createdAt', order: 'DESC' }} perPage={25}>
      <Datagrid rowClick="show" bulkActionButtons={false}>
        <DateField source="createdAt" label="Thời điểm" showTime />
        <FunctionField<AdminAuditLogSummary>
          label="Quản trị viên"
          render={(r) => r.actorName || r.actorEmail || r.actorUserId}
        />
        <FunctionField<AdminAuditLogSummary>
          label="Hành động"
          render={(r) => <Chip size="small" label={r.action} variant="outlined" color="primary" />}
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

export function AuditLogShow() {
  return (
    <Show>
      <SimpleShowLayout>
        <TextField source="id" label="Audit Log ID" />
        <DateField source="createdAt" label="Thời điểm" showTime />
        <TextField source="actorUserId" label="Actor User ID" />
        <TextField source="actorName" label="Quản trị viên" emptyText="—" />
        <TextField source="actorEmail" label="Email" emptyText="—" />
        <TextField source="action" label="Hành động" />
        <TextField source="targetType" label="Loại đối tượng" />
        <TextField source="targetId" label="Target ID" emptyText="—" />
        <TextField source="summary" label="Tóm tắt" />
        <FunctionField<AdminAuditLogSummary>
          label="Metadata JSON"
          render={(r) => (
            <Box
              component="pre"
              sx={{
                p: 1.5,
                borderRadius: 1,
                bgcolor: 'action.hover',
                overflowX: 'auto',
                fontSize: 13,
                m: 0,
              }}
            >
              {formatMetadata(r.metadataJson)}
            </Box>
          )}
        />
      </SimpleShowLayout>
    </Show>
  );
}
