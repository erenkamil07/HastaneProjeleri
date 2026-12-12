import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede API ve mock servislerine proxy: CORS ayarına gerek kalmaz.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5100',
      '/mock': 'http://localhost:5200',
    },
  },
})
