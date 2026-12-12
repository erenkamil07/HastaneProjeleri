import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede MiniEpikriz API'sine proxy.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5178,
    proxy: { '/api': 'http://localhost:5700' },
  },
})
