import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// En desarrollo la API corre en http://localhost:5080 (spec §10.5); el cliente le habla siempre por /api,
// igual que detrás del nginx del compose.
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': { target: process.env.API_URL ?? 'http://localhost:5080', changeOrigin: true },
    },
  },
})
