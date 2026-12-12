import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede MiniNobet API'sine proxy.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5177,
    proxy: { '/api': 'http://localhost:5600' },
  },
})
