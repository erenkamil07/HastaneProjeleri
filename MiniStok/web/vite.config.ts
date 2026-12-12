import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede MiniStok API'sine proxy.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5175,
    proxy: { '/api': 'http://localhost:5400' },
  },
})
