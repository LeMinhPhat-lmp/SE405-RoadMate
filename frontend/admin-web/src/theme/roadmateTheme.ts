import { defaultDarkTheme, defaultLightTheme, type RaThemeOptions } from 'react-admin';
import { alpha } from '@mui/material/styles';

const FONT_FAMILY = '"Inter", "Segoe UI", system-ui, -apple-system, sans-serif';
export const MONO_FONT_FAMILY = '"JetBrains Mono", ui-monospace, SFMono-Regular, Menlo, monospace';

const sharedTypography = {
  fontFamily: FONT_FAMILY,
  h4: { fontWeight: 800, letterSpacing: '-0.02em' },
  h5: { fontWeight: 700, letterSpacing: '-0.015em' },
  h6: { fontWeight: 700, letterSpacing: '-0.01em' },
  subtitle1: { fontWeight: 600 },
  subtitle2: { fontWeight: 600 },
  button: {
    fontWeight: 600,
    textTransform: 'none' as const,
  },
};

function buildComponents(mode: 'light' | 'dark'): RaThemeOptions['components'] {
  const isDark = mode === 'dark';
  const primaryMain = isDark ? '#4EA8C2' : '#0F4C5C';
  const borderColor = isDark ? 'rgba(148, 163, 184, 0.14)' : 'rgba(15, 23, 42, 0.08)';
  const subtleBg = isDark ? 'rgba(148, 163, 184, 0.06)' : 'rgba(15, 76, 92, 0.035)';
  const hoverBg = isDark ? 'rgba(148, 163, 184, 0.09)' : 'rgba(15, 76, 92, 0.045)';
  const cardBg = isDark ? '#162033' : '#FFFFFF';
  const pageBg = isDark ? '#0B1220' : '#F4F7F9';

  return {
    MuiCssBaseline: {
      styleOverrides: {
        body: {
          backgroundColor: pageBg,
        },
      },
    },
    MuiPaper: {
      defaultProps: {
        elevation: 0,
      },
      styleOverrides: {
        root: {
          backgroundImage: 'none',
        },
        outlined: {
          borderColor,
        },
      },
    },
    MuiCard: {
      defaultProps: {
        elevation: 0,
      },
      styleOverrides: {
        root: {
          borderRadius: 14,
          border: `1px solid ${borderColor}`,
          backgroundColor: cardBg,
          boxShadow: isDark
            ? '0 1px 2px rgba(0, 0, 0, 0.35)'
            : '0 1px 3px rgba(15, 23, 42, 0.04), 0 1px 2px rgba(15, 23, 42, 0.02)',
        },
      },
    },
    MuiCardHeader: {
      styleOverrides: {
        root: {
          padding: '18px 20px 14px',
        },
        title: {
          fontSize: '1rem',
          fontWeight: 700,
          letterSpacing: '-0.01em',
        },
        subheader: {
          fontSize: '0.8125rem',
          marginTop: 2,
        },
      },
    },
    MuiCardContent: {
      styleOverrides: {
        root: {
          padding: 20,
          '&:last-child': {
            paddingBottom: 20,
          },
        },
      },
    },
    MuiButton: {
      defaultProps: {
        disableElevation: true,
      },
      styleOverrides: {
        root: {
          borderRadius: 9,
          textTransform: 'none',
          fontWeight: 600,
          transition: 'all 150ms cubic-bezier(0.4, 0, 0.2, 1)',
        },
        sizeSmall: {
          padding: '5px 12px',
          fontSize: '0.8125rem',
        },
        sizeMedium: {
          padding: '7px 16px',
        },
        outlined: {
          borderColor: isDark ? 'rgba(148, 163, 184, 0.24)' : 'rgba(15, 23, 42, 0.14)',
        },
      },
    },
    MuiIconButton: {
      styleOverrides: {
        root: {
          borderRadius: 9,
          transition: 'background-color 150ms ease, transform 150ms ease',
        },
      },
    },
    MuiChip: {
      styleOverrides: {
        root: {
          fontWeight: 600,
          borderRadius: 8,
        },
        sizeSmall: {
          height: 24,
          fontSize: '0.75rem',
        },
      },
    },
    MuiOutlinedInput: {
      styleOverrides: {
        root: {
          borderRadius: 10,
          backgroundColor: isDark ? 'rgba(15, 23, 42, 0.45)' : '#FFFFFF',
          '& .MuiOutlinedInput-notchedOutline': {
            borderColor: isDark ? 'rgba(148, 163, 184, 0.22)' : 'rgba(15, 23, 42, 0.14)',
          },
          '&:hover .MuiOutlinedInput-notchedOutline': {
            borderColor: isDark ? 'rgba(148, 163, 184, 0.4)' : 'rgba(15, 76, 92, 0.35)',
          },
        },
      },
    },
    MuiDialog: {
      styleOverrides: {
        paper: {
          borderRadius: 16,
          border: `1px solid ${borderColor}`,
          boxShadow: isDark
            ? '0 24px 48px rgba(0, 0, 0, 0.65)'
            : '0 24px 48px rgba(15, 23, 42, 0.16)',
        },
      },
    },
    MuiTooltip: {
      defaultProps: {
        arrow: true,
      },
      styleOverrides: {
        tooltip: {
          borderRadius: 8,
          fontSize: '0.75rem',
          fontWeight: 500,
          padding: '6px 10px',
        },
      },
    },
    MuiTableHead: {
      styleOverrides: {
        root: {
          '& .MuiTableCell-head': {
            backgroundColor: subtleBg,
            fontWeight: 700,
            fontSize: '0.75rem',
            letterSpacing: '0.03em',
            textTransform: 'uppercase',
            color: isDark ? '#94A3B8' : '#475569',
            borderBottom: `1px solid ${borderColor}`,
            paddingTop: 12,
            paddingBottom: 12,
            whiteSpace: 'nowrap',
          },
        },
      },
    },
    MuiTableRow: {
      styleOverrides: {
        root: {
          transition: 'background-color 140ms ease',
          '&.MuiTableRow-hover:hover': {
            backgroundColor: hoverBg,
          },
          '&:last-child td': {
            borderBottom: 0,
          },
        },
      },
    },
    MuiTableCell: {
      styleOverrides: {
        body: {
          borderBottom: `1px solid ${borderColor}`,
          paddingTop: 12,
          paddingBottom: 12,
          fontSize: '0.875rem',
        },
      },
    },
    MuiTablePagination: {
      styleOverrides: {
        root: {
          borderTop: `1px solid ${borderColor}`,
        },
      },
    },
    MuiAlert: {
      styleOverrides: {
        root: {
          borderRadius: 12,
        },
      },
    },

    // React-Admin layout & component overrides
    RaLayout: {
      styleOverrides: {
        root: {
          minWidth: 0,
          width: '100%',
          overflowX: 'hidden',
          backgroundColor: pageBg,
          '& .RaLayout-appFrame': {
            marginTop: 60,
            minWidth: 0,
            width: '100%',
          },
          '& .RaLayout-contentWithSidebar': {
            minWidth: 0,
            width: '100%',
          },
          '& .RaLayout-content': {
            minWidth: 0,
            flex: 1,
            backgroundColor: pageBg,
            padding: '20px 28px 36px',
            '@media (max-width: 900px)': {
              padding: '16px 16px 28px',
            },
          },
        },
      },
    },
    RaSidebar: {
      styleOverrides: {
        root: {
          '& .RaSidebar-fixed': {
            height: 'calc(100vh - 60px)',
            overflowY: 'auto',
            borderRight: `1px solid ${borderColor}`,
            backgroundColor: cardBg,
            paddingBottom: 16,
          },
          '& .MuiDrawer-paper': {
            borderRight: `1px solid ${borderColor}`,
            backgroundColor: cardBg,
          },
        },
      },
    },
    RaMenuItemLink: {
      styleOverrides: {
        root: {
          margin: '2px 10px',
          padding: '9px 12px',
          borderRadius: 10,
          fontSize: '0.875rem',
          fontWeight: 500,
          color: isDark ? '#CBD5E1' : '#334155',
          transition: 'all 150ms ease',
          '& .RaMenuItemLink-icon': {
            minWidth: 34,
            color: isDark ? '#94A3B8' : '#64748B',
            transition: 'color 150ms ease',
          },
          '&:hover': {
            backgroundColor: hoverBg,
            color: isDark ? '#F8FAFC' : '#0F172A',
          },
          '&.RaMenuItemLink-active': {
            backgroundColor: alpha(primaryMain, isDark ? 0.18 : 0.11),
            color: primaryMain,
            fontWeight: 700,
            '& .RaMenuItemLink-icon': {
              color: primaryMain,
            },
          },
        },
      },
    },
    RaList: {
      styleOverrides: {
        root: {
          animation: 'roadmate-fade-in 0.2s ease-out',
          '& .RaList-main': {
            minWidth: 0,
          },
          '& .RaList-actions': {
            alignItems: 'center',
            gap: 10,
            minHeight: 48,
            paddingTop: 0,
            paddingBottom: 14,
          },
          '& .RaList-content': {
            borderRadius: 14,
            border: `1px solid ${borderColor}`,
            backgroundColor: cardBg,
            overflow: 'hidden',
            boxShadow: isDark
              ? '0 1px 2px rgba(0, 0, 0, 0.35)'
              : '0 1px 3px rgba(15, 23, 42, 0.04)',
          },
        },
      },
    },
    RaFilterForm: {
      styleOverrides: {
        root: {
          gap: 10,
          alignItems: 'center',
          paddingTop: 0,
          minHeight: 44,
          '& .RaFilterForm-filterFormInput': {
            marginTop: 0,
            marginBottom: 0,
          },
          '& .MuiFormControl-root': {
            marginTop: 0,
            marginBottom: 0,
          },
        },
      },
    },
    RaDatagrid: {
      styleOverrides: {
        root: {
          '& .RaDatagrid-tableWrapper': {
            overflowX: 'auto',
          },
          '& .RaDatagrid-row': {
            cursor: 'pointer',
          },
          '& .RaDatagrid-headerCell': {
            backgroundColor: subtleBg,
          },
        },
      },
    },
    RaShow: {
      styleOverrides: {
        root: {
          animation: 'roadmate-fade-in 0.2s ease-out',
          '& .RaShow-main': {
            marginTop: 0,
          },
          '& .RaShow-card': {
            backgroundColor: 'transparent',
            border: 'none',
            boxShadow: 'none',
            overflow: 'visible',
          },
        },
      },
    },
  };
}

export const roadmateLightTheme: RaThemeOptions = {
  ...defaultLightTheme,
  sidebar: {
    width: 256,
    closedWidth: 68,
  },
  palette: {
    ...defaultLightTheme.palette,
    mode: 'light',
    primary: {
      main: '#0F4C5C',
      light: '#2D6A7B',
      dark: '#0A333E',
    },
    secondary: {
      main: '#D95D39',
      light: '#E37E61',
      dark: '#A93F21',
    },
    success: {
      main: '#059669',
      light: '#10B981',
      dark: '#047857',
    },
    warning: {
      main: '#D97706',
      light: '#F59E0B',
      dark: '#B45309',
    },
    error: {
      main: '#DC2626',
      light: '#EF4444',
      dark: '#B91C1C',
    },
    background: {
      default: '#F4F7F9',
      paper: '#FFFFFF',
    },
    text: {
      primary: '#0F172A',
      secondary: '#475569',
    },
    divider: 'rgba(15, 23, 42, 0.08)',
  },
  shape: {
    borderRadius: 12,
  },
  typography: sharedTypography,
  components: buildComponents('light'),
};

export const roadmateDarkTheme: RaThemeOptions = {
  ...defaultDarkTheme,
  sidebar: {
    width: 256,
    closedWidth: 68,
  },
  palette: {
    ...defaultDarkTheme.palette,
    mode: 'dark',
    primary: {
      main: '#4EA8C2',
      light: '#76BFD4',
      dark: '#33839B',
    },
    secondary: {
      main: '#F07C56',
      light: '#F49B7D',
      dark: '#C95D3A',
    },
    success: {
      main: '#10B981',
      light: '#34D399',
      dark: '#059669',
    },
    warning: {
      main: '#F59E0B',
      light: '#FBBF24',
      dark: '#D97706',
    },
    error: {
      main: '#EF4444',
      light: '#F87171',
      dark: '#DC2626',
    },
    background: {
      default: '#0B1220',
      paper: '#162033',
    },
    text: {
      primary: '#F1F5F9',
      secondary: '#94A3B8',
    },
    divider: 'rgba(148, 163, 184, 0.14)',
  },
  shape: {
    borderRadius: 12,
  },
  typography: sharedTypography,
  components: buildComponents('dark'),
};
