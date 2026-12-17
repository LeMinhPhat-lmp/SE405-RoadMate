import { defaultDarkTheme, defaultLightTheme } from 'react-admin';
import type { ThemeOptions } from '@mui/material';

export const roadmateLightTheme: ThemeOptions = {
  ...defaultLightTheme,
  palette: {
    ...defaultLightTheme.palette,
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
    background: {
      default: '#F4F6F8',
      paper: '#FFFFFF',
    },
  },
  shape: {
    borderRadius: 10,
  },
  typography: {
    fontFamily: '"Inter", "Segoe UI", system-ui, -apple-system, sans-serif',
    h5: { fontWeight: 700 },
    h6: { fontWeight: 600 },
  },
};

export const roadmateDarkTheme: ThemeOptions = {
  ...defaultDarkTheme,
  palette: {
    ...defaultDarkTheme.palette,
    primary: {
      main: '#4EA8C2',
    },
    secondary: {
      main: '#F07C56',
    },
    background: {
      default: '#0F172A',
      paper: '#1E293B',
    },
  },
  shape: {
    borderRadius: 10,
  },
};
