import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: process.env.VITE_API_PROXY_TARGET || 'http://localhost:8080',
        changeOrigin: true,
      },
    },
  },
  test: {
    environment: 'node',
    globals: true,
    server: {
      deps: {
        inline: ['react-admin', 'ra-ui-materialui', 'ra-core', '@mui/material', '@mui/icons-material'],
      },
    },
  },
});
