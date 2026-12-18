import basicSsl from '@vitejs/plugin-basic-ssl'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede DozKalkan API'sine proxy. `npm run dev:telefon` aynı sunucuyu yerel ağa HTTPS ile açar:
// tarayıcılar kamerayı yalnızca güvenli bağlamda (HTTPS ya da localhost) verir.
export default defineConfig(({ mode }) => ({
  plugins: [react(), ...(mode === 'telefon' ? [basicSsl()] : [])],
  server: {
    port: 5179,
    strictPort: true,
    proxy: { '/api': 'http://localhost:5800' },
  },
  optimizeDeps: { exclude: ['barcode-detector', 'zxing-wasm'] },
}))
