import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://127.0.0.1:5177',
    },
  },
  build: {
    outDir: '../src/IRacingStudio.App/wwwroot',
    emptyOutDir: true,
  },
})
