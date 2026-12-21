import { useCallback, useEffect, useRef, useState } from 'react';
import { useLoading, useRefresh } from 'react-admin';
import { Button, IconButton, Tooltip, type ButtonProps } from '@mui/material';
import RefreshIcon from '@mui/icons-material/Refresh';
import { emitGlobalRefresh, subscribeGlobalBusy } from '../lib/refreshBus';

const MIN_SPIN_MS = 650;

export function useGlobalBusy(): boolean {
  const raLoading = useLoading();
  const [customBusy, setCustomBusy] = useState(0);

  useEffect(() => {
    return subscribeGlobalBusy(setCustomBusy);
  }, []);

  return raLoading || customBusy > 0;
}

interface SpinningRefreshButtonProps {
  variant?: 'icon' | 'button';
  label?: string;
  tooltip?: string;
  loading?: boolean;
  onRefresh?: () => Promise<unknown> | void;
  size?: 'small' | 'medium';
  buttonVariant?: ButtonProps['variant'];
}

export function SpinningRefreshButton({
  variant = 'icon',
  label = 'Làm mới',
  tooltip = 'Làm mới dữ liệu',
  loading,
  onRefresh,
  size = 'small',
  buttonVariant = 'outlined',
}: SpinningRefreshButtonProps) {
  const raRefresh = useRefresh();
  const globalBusy = useGlobalBusy();
  const [minSpinning, setMinSpinning] = useState(false);
  const [localLoading, setLocalLoading] = useState(false);
  const timerRef = useRef<number | null>(null);

  useEffect(() => {
    return () => {
      if (timerRef.current !== null) {
        window.clearTimeout(timerRef.current);
      }
    };
  }, []);

  const isExternallyLoading = loading !== undefined ? loading : globalBusy;
  const isSpinning = minSpinning || localLoading || isExternallyLoading;

  const handleClick = useCallback(async () => {
    if (timerRef.current !== null) {
      window.clearTimeout(timerRef.current);
    }
    setMinSpinning(true);
    timerRef.current = window.setTimeout(() => {
      setMinSpinning(false);
      timerRef.current = null;
    }, MIN_SPIN_MS);

    if (onRefresh) {
      setLocalLoading(true);
      try {
        await onRefresh();
      } finally {
        setLocalLoading(false);
      }
    } else {
      raRefresh();
      emitGlobalRefresh();
    }
  }, [onRefresh, raRefresh]);

  const iconEl = (
    <RefreshIcon
      fontSize={size === 'small' ? 'small' : 'medium'}
      className={isSpinning ? 'roadmate-spin' : undefined}
      sx={{
        display: 'block',
        transformOrigin: 'center center',
      }}
    />
  );

  if (variant === 'button') {
    return (
      <Tooltip title={tooltip}>
        <span>
          <Button
            variant={buttonVariant}
            size={size}
            startIcon={iconEl}
            onClick={() => void handleClick()}
            aria-label={tooltip}
            sx={{
              minWidth: 108,
              whiteSpace: 'nowrap',
            }}
          >
            {label}
          </Button>
        </span>
      </Tooltip>
    );
  }

  return (
    <Tooltip title={isSpinning ? 'Đang làm mới...' : tooltip}>
      <IconButton
        color="inherit"
        size={size}
        onClick={() => void handleClick()}
        aria-label={tooltip}
        sx={{
          width: 36,
          height: 36,
          color: isSpinning ? 'primary.main' : 'text.secondary',
          '&:hover': {
            color: 'primary.main',
          },
        }}
      >
        {iconEl}
      </IconButton>
    </Tooltip>
  );
}
