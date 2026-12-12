import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede MiniRandevu API'sine proxy.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5176,
    proxy: { '/api': 'http://localhost:5500' },
  },
})
