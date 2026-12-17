import { useState } from 'react';
import {
  Button,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
  TextField,
} from '@mui/material';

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

  const handleClose = () => {
    if (loading) return;
    setReason('');
    onClose();
  };

  const handleConfirm = async () => {
    await onConfirm(reason);
    setReason('');
  };

  return (
    <Dialog open={open} onClose={handleClose} fullWidth maxWidth="sm">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: showReasonField ? 2 : 0 }}>{description}</DialogContentText>
        {showReasonField && (
          <TextField
            autoFocus
            fullWidth
            multiline
            minRows={2}
            maxRows={5}
            label={reasonLabel}
            placeholder={reasonPlaceholder}
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            inputProps={{ maxLength: 500 }}
          />
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button onClick={handleClose} disabled={loading}>
          Hủy
        </Button>
        <Button
          variant="contained"
          color={confirmColor}
          onClick={() => void handleConfirm()}
          disabled={loading}
        >
          {confirmLabel}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
