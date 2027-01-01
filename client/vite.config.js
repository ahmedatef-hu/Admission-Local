import { defineConfig } from 'vite'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig({
  plugins: [
    tailwindcss(),
    react(),
  ],
  build: {
    outDir: 'dist',
    assetsDir: 'assets',
    sourcemap: false,
    // Raise the warning threshold — ag-grid is inherently large and
    // already split into its own chunk; we acknowledge it intentionally.
    chunkSizeWarningLimit: 1200,
    rollupOptions: {
      output: {
        manualChunks(id) {
          // ── Core React runtime ──────────────────────────────────────────
          if (id.includes('node_modules/react/') ||
              id.includes('node_modules/react-dom/') ||
              id.includes('node_modules/react-is/') ||
              id.includes('node_modules/scheduler/')) {
            return 'react-vendor';
          }

          // ── Router ──────────────────────────────────────────────────────
          if (id.includes('node_modules/react-router') ||
              id.includes('node_modules/@remix-run/')) {
            return 'router';
          }

          // ── Icons (lucide) – large icon set, isolated from app code ─────
          if (id.includes('node_modules/lucide-react')) {
            return 'icons';
          }

          // ── Charts (recharts + dependencies) ────────────────────────────
          if (id.includes('node_modules/recharts') ||
              id.includes('node_modules/d3-') ||
              id.includes('node_modules/victory-') ||
              id.includes('node_modules/es-toolkit')) {
            return 'charts';
          }

          // ── AG-Grid (data grid) ──────────────────────────────────────────
          if (id.includes('node_modules/ag-grid-')) {
            return 'grid';
          }

          // ── HTTP / Auth utilities ────────────────────────────────────────
          if (id.includes('node_modules/axios') ||
              id.includes('node_modules/jwt-decode')) {
            return 'utils';
          }
        },
      },
    },
  },
  server: {
    port: 5173,
    host: true,
    proxy: {
      '/api': {
        target: 'http://127.0.0.1:5253',
        changeOrigin: true,
        secure: false,
      },
    },
  },
  preview: {
    port: 4173,
    host: true,
  },
})
