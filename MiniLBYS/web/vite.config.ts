import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede LBYS API'sine ve cihaz simülatörüne proxy.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5174,
    proxy: {
      '/api': 'http://localhost:5300',
      '/sim': 'http://localhost:5301',
    },
  },
})
