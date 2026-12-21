import { useEffect, useState } from 'react';
import {
  Box,
  Button,
  CircularProgress,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
  Stack,
  TextField,
  Typography,
  alpha,
  useTheme,
} from '@mui/material';
import WarningAmberRoundedIcon from '@mui/icons-material/WarningAmberRounded';
import ErrorOutlineRoundedIcon from '@mui/icons-material/ErrorOutlineRounded';
import CheckCircleOutlineRoundedIcon from '@mui/icons-material/CheckCircleOutlineRounded';
import InfoOutlinedIcon from '@mui/icons-material/InfoOutlined';

interface ReasonActionDialogProps {
  open: boolean;
  title: string;
  description: string;
  confirmLabel: string;
  confirmColor?: 'primary' | 'error' | 'warning' | 'success';
  reasonLabel?: string;
  reasonPlaceholder?: string;
  showReasonField?: boolean;
  loading?: boolean;
  onClose: () => void;
  onConfirm: (reason: string) => Promise<void> | void;
}

const MAX_REASON_LENGTH = 500;

export function ReasonActionDialog({
  open,
  title,
  description,
  confirmLabel,
  confirmColor = 'error',
  reasonLabel = 'Lý do / Ghi chú (tùy chọn)',
  reasonPlaceholder = 'Nhập lý do để lưu vào nhật ký quản trị...',
  showReasonField = true,
  loading = false,
  onClose,
  onConfirm,
}: ReasonActionDialogProps) {
  const [reason, setReason] = useState('');
  const theme = useTheme();

  useEffect(() => {
    if (!open) {
      setReason('');
    }
  }, [open]);

  const handleClose = () => {
    if (loading) return;
    setReason('');
    onClose();
  };

  const handleConfirm = async () => {
    await onConfirm(reason);
    setReason('');
  };

  const accentColor = theme.palette[confirmColor].main;
  const IconComp =
    confirmColor === 'error'
      ? ErrorOutlineRoundedIcon
      : confirmColor === 'warning'
        ? WarningAmberRoundedIcon
        : confirmColor === 'success'
          ? CheckCircleOutlineRoundedIcon
          : InfoOutlinedIcon;

  return (
    <Dialog open={open} onClose={handleClose} fullWidth maxWidth="sm">
      <DialogTitle sx={{ pb: 1.25 }}>
        <Stack direction="row" spacing={1.5} alignItems="center">
          <Box
            sx={{
              width: 40,
              height: 40,
              borderRadius: 2.5,
              bgcolor: alpha(accentColor, 0.12),
              color: accentColor,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              flexShrink: 0,
            }}
          >
            <IconComp />
          </Box>
          <Typography variant="h6" sx={{ fontWeight: 700, lineHeight: 1.3 }}>
            {title}
          </Typography>
        </Stack>
      </DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: showReasonField ? 2.25 : 0, color: 'text.secondary' }}>
          {description}
        </DialogContentText>
        {showReasonField && (
          <TextField
            autoFocus
            fullWidth
            multiline
            minRows={3}
            maxRows={6}
            label={reasonLabel}
            placeholder={reasonPlaceholder}
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            disabled={loading}
            inputProps={{ maxLength: MAX_REASON_LENGTH }}
            helperText={
              <Box
                component="span"
                sx={{ display: 'flex', justifyContent: 'space-between', width: '100%' }}
              >
                <span>Ghi chú sẽ được lưu trong nhật ký quản trị.</span>
                <span>
                  {reason.length}/{MAX_REASON_LENGTH}
                </span>
              </Box>
            }
          />
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2.5, pt: 1, gap: 1 }}>
        <Button onClick={handleClose} disabled={loading} color="inherit">
          Hủy
        </Button>
        <Button
          variant="contained"
          color={confirmColor}
          onClick={() => void handleConfirm()}
          disabled={loading}
          startIcon={loading ? <CircularProgress size={16} color="inherit" /> : undefined}
        >
          {loading ? 'Đang xử lý...' : confirmLabel}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
