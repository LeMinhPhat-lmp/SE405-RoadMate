import { useState, type ReactNode } from 'react';
import {
  ExportButton,
  FilterButton,
  TopToolbar,
  useListContext,
  useNotify,
} from 'react-admin';
import { Link as RouterLink } from 'react-router-dom';
import {
  Avatar,
  Box,
  Button,
  Card,
  CardContent,
  Divider,
  IconButton,
  Stack,
  Tooltip,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded';
import ContentCopyRoundedIcon from '@mui/icons-material/ContentCopyRounded';
import CheckRoundedIcon from '@mui/icons-material/CheckRounded';
import InboxRoundedIcon from '@mui/icons-material/InboxRounded';
import FilterAltOffRoundedIcon from '@mui/icons-material/FilterAltOffRounded';
import { MONO_FONT_FAMILY } from '../theme/roadmateTheme';
import { SpinningRefreshButton } from './SpinningRefreshButton';

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return date.toLocaleString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export function formatRelativeTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = new Date(iso);
  const ts = date.getTime();
  if (Number.isNaN(ts)) return iso;
  const diffSec = Math.round((Date.now() - ts) / 1000);
  if (diffSec < 45) return 'Vừa xong';
  const diffMin = Math.round(diffSec / 60);
  if (diffMin < 60) return `${diffMin} phút trước`;
  const diffHour = Math.round(diffMin / 60);
  if (diffHour < 24) return `${diffHour} giờ trước`;
  const diffDay = Math.round(diffHour / 24);
  if (diffDay < 30) return `${diffDay} ngày trước`;
  return date.toLocaleDateString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  });
}

export function RelativeTimeText({ value }: { value: string | null | undefined }) {
  if (!value) {
    return (
      <Typography variant="body2" color="text.secondary">
        —
      </Typography>
    );
  }
  return (
    <Tooltip title={formatDateTime(value)}>
      <Typography
        component="span"
        variant="body2"
        color="text.secondary"
        sx={{ whiteSpace: 'nowrap', fontVariantNumeric: 'tabular-nums' }}
      >
        {formatRelativeTime(value)}
      </Typography>
    </Tooltip>
  );
}

const AVATAR_PALETTE = [
  '#0F4C5C',
  '#2563EB',
  '#059669',
  '#D97706',
  '#7C3AED',
  '#DB2777',
  '#0284C7',
  '#DC2626',
];

function hashColor(seed: string): string {
  let hash = 0;
  for (let i = 0; i < seed.length; i += 1) {
    hash = (hash * 31 + seed.charCodeAt(i)) >>> 0;
  }
  return AVATAR_PALETTE[hash % AVATAR_PALETTE.length];
}

export function getNameInitials(name: string | null | undefined): string {
  if (!name?.trim()) return '?';
  const parts = name.trim().split(/\s+/);
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

export function UserIdentityCell({
  name,
  subtitle,
  avatarUrl,
  size = 32,
}: {
  name: string;
  subtitle?: string | null;
  avatarUrl?: string | null;
  size?: number;
}) {
  return (
    <Stack direction="row" spacing={1.25} alignItems="center" sx={{ minWidth: 0 }}>
      <Avatar
        src={avatarUrl ?? undefined}
        sx={{
          width: size,
          height: size,
          fontSize: Math.max(11, Math.round(size * 0.38)),
          fontWeight: 700,
          bgcolor: hashColor(name || 'user'),
          color: 'common.white',
          flexShrink: 0,
        }}
      >
        {getNameInitials(name)}
      </Avatar>
      <Box sx={{ minWidth: 0 }}>
        <Typography variant="body2" sx={{ fontWeight: 600 }} noWrap>
          {name}
        </Typography>
        {subtitle && (
          <Typography variant="caption" color="text.secondary" noWrap sx={{ display: 'block' }}>
            {subtitle}
          </Typography>
        )}
      </Box>
    </Stack>
  );
}

export function CopyableValue({
  value,
  mono = true,
  maxWidth = 280,
  label = 'Sao chép',
}: {
  value: string | null | undefined;
  mono?: boolean;
  maxWidth?: number | string;
  label?: string;
}) {
  const [copied, setCopied] = useState(false);
  const notify = useNotify();

  if (!value) {
    return (
      <Typography variant="body2" color="text.secondary">
        —
      </Typography>
    );
  }

  const handleCopy = async (e: React.MouseEvent) => {
    e.stopPropagation();
    try {
      await navigator.clipboard.writeText(value);
      setCopied(true);
      notify('Đã sao chép vào clipboard', { type: 'info' });
      window.setTimeout(() => setCopied(false), 1500);
    } catch {
      notify('Không thể sao chép tự động.', { type: 'warning' });
    }
  };

  return (
    <Stack direction="row" spacing={0.5} alignItems="center" sx={{ maxWidth, minWidth: 0 }}>
      <Tooltip title={value}>
        <Typography
          variant="body2"
          noWrap
          sx={{
            fontFamily: mono ? MONO_FONT_FAMILY : undefined,
            fontSize: mono ? '0.8125rem' : undefined,
            color: 'text.primary',
          }}
        >
          {value}
        </Typography>
      </Tooltip>
      <Tooltip title={copied ? 'Đã sao chép!' : label}>
        <IconButton
          size="small"
          onClick={(e) => void handleCopy(e)}
          aria-label={label}
          sx={{
            p: 0.4,
            color: copied ? 'success.main' : 'text.secondary',
            flexShrink: 0,
          }}
        >
          {copied ? (
            <CheckRoundedIcon sx={{ fontSize: 15 }} />
          ) : (
            <ContentCopyRoundedIcon sx={{ fontSize: 14 }} />
          )}
        </IconButton>
      </Tooltip>
    </Stack>
  );
}

export function ListToolbarActions({
  hasOptionalFilters = false,
  showExport = true,
}: {
  hasOptionalFilters?: boolean;
  showExport?: boolean;
}) {
  return (
    <TopToolbar sx={{ alignItems: 'center', gap: 1, minHeight: 'auto !important', py: 0 }}>
      {hasOptionalFilters && <FilterButton />}
      <SpinningRefreshButton variant="button" size="small" />
      {showExport && (
        <ExportButton
          label="Xuất CSV"
          sx={{
            height: 32,
            borderRadius: '9px',
            border: '1px solid',
            borderColor: 'divider',
            px: 1.5,
          }}
        />
      )}
    </TopToolbar>
  );
}

export function ListEmptyState({
  title = 'Chưa có dữ liệu',
  subtitle = 'Không tìm thấy bản ghi nào phù hợp với điều kiện hiện tại.',
  icon,
}: {
  title?: string;
  subtitle?: string;
  icon?: ReactNode;
}) {
  const { filterValues, setFilters } = useListContext();
  const hasFilters = Object.keys(filterValues ?? {}).length > 0;
  const theme = useTheme();

  return (
    <Box
      sx={{
        py: 8,
        px: 3,
        textAlign: 'center',
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        gap: 1.25,
      }}
    >
      <Box
        sx={{
          width: 56,
          height: 56,
          borderRadius: 3,
          bgcolor: alpha(theme.palette.primary.main, 0.08),
          color: 'primary.main',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          mb: 0.5,
        }}
      >
        {icon ?? <InboxRoundedIcon sx={{ fontSize: 28 }} />}
      </Box>
      <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>
        {hasFilters ? 'Không tìm thấy kết quả khớp bộ lọc' : title}
      </Typography>
      <Typography variant="body2" color="text.secondary" sx={{ maxWidth: 400 }}>
        {subtitle}
      </Typography>
      {hasFilters && (
        <Button
          variant="outlined"
          size="small"
          startIcon={<FilterAltOffRoundedIcon />}
          onClick={() => setFilters({}, {})}
          sx={{ mt: 1 }}
        >
          Xóa tất cả bộ lọc
        </Button>
      )}
    </Box>
  );
}

export function DetailPageHeader({
  backTo,
  backLabel = 'Quay lại danh sách',
  icon,
  title,
  subtitle,
  badges,
  actions,
}: {
  backTo: string;
  backLabel?: string;
  icon?: ReactNode;
  title: ReactNode;
  subtitle?: ReactNode;
  badges?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <Box sx={{ mb: 2.5 }}>
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        justifyContent="space-between"
        alignItems={{ xs: 'flex-start', sm: 'center' }}
        spacing={1.5}
        sx={{ mb: 2 }}
      >
        <Button
          component={RouterLink}
          to={backTo}
          size="small"
          color="inherit"
          startIcon={<ArrowBackRoundedIcon fontSize="small" />}
          sx={{ color: 'text.secondary', '&:hover': { color: 'text.primary' } }}
        >
          {backLabel}
        </Button>
        <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
          <SpinningRefreshButton variant="button" size="small" />
          {actions}
        </Stack>
      </Stack>

      <Card>
        <CardContent sx={{ p: { xs: 2, sm: 2.5 } }}>
          <Stack
            direction={{ xs: 'column', sm: 'row' }}
            spacing={2}
            alignItems={{ xs: 'flex-start', sm: 'center' }}
            justifyContent="space-between"
          >
            <Stack direction="row" spacing={2} alignItems="center" sx={{ minWidth: 0 }}>
              {icon}
              <Box sx={{ minWidth: 0 }}>
                <Typography variant="h5" sx={{ fontWeight: 700, lineHeight: 1.25 }}>
                  {title}
                </Typography>
                {subtitle && (
                  <Box sx={{ mt: 0.5, color: 'text.secondary' }}>{subtitle}</Box>
                )}
              </Box>
            </Stack>
            {badges && (
              <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
                {badges}
              </Stack>
            )}
          </Stack>
        </CardContent>
      </Card>
    </Box>
  );
}

export function InfoSectionCard({
  title,
  subtitle,
  icon,
  action,
  children,
}: {
  title: string;
  subtitle?: string;
  icon?: ReactNode;
  action?: ReactNode;
  children: ReactNode;
}) {
  return (
    <Card sx={{ height: '100%' }}>
      <Box
        sx={{
          px: 2.5,
          py: 1.75,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 1.5,
        }}
      >
        <Stack direction="row" spacing={1.25} alignItems="center" sx={{ minWidth: 0 }}>
          {icon && (
            <Box sx={{ color: 'primary.main', display: 'flex', alignItems: 'center' }}>
              {icon}
            </Box>
          )}
          <Box sx={{ minWidth: 0 }}>
            <Typography variant="subtitle1" sx={{ fontWeight: 700, lineHeight: 1.25 }}>
              {title}
            </Typography>
            {subtitle && (
              <Typography variant="caption" color="text.secondary">
                {subtitle}
              </Typography>
            )}
          </Box>
        </Stack>
        {action}
      </Box>
      <Divider />
      <CardContent sx={{ p: 2.5 }}>{children}</CardContent>
    </Card>
  );
}

export function InfoRow({
  label,
  value,
  divider = true,
}: {
  label: string;
  value: ReactNode;
  divider?: boolean;
}) {
  return (
    <Box
      sx={{
        display: 'flex',
        flexDirection: { xs: 'column', sm: 'row' },
        justifyContent: 'space-between',
        alignItems: { xs: 'flex-start', sm: 'center' },
        gap: { xs: 0.5, sm: 2 },
        py: 1.25,
        borderBottom: divider ? '1px solid' : 'none',
        borderColor: 'divider',
        '&:first-of-type': { pt: 0 },
        '&:last-of-type': { pb: 0, borderBottom: 'none' },
      }}
    >
      <Typography variant="body2" color="text.secondary" sx={{ fontWeight: 500, flexShrink: 0 }}>
        {label}
      </Typography>
      <Box
        sx={{
          textAlign: { xs: 'left', sm: 'right' },
          minWidth: 0,
          maxWidth: { xs: '100%', sm: '65%' },
          fontWeight: 500,
        }}
      >
        {typeof value === 'string' || typeof value === 'number' ? (
          <Typography variant="body2" sx={{ fontWeight: 600, wordBreak: 'break-word' }}>
            {value}
          </Typography>
        ) : (
          value
        )}
      </Box>
    </Box>
  );
}
