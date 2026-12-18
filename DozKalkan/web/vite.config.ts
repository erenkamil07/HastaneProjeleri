import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede DozKalkan API'sine proxy.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5179,
    strictPort: true,
    proxy: { '/api': 'http://localhost:5800' },
  },
})
