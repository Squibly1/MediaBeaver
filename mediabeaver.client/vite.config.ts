import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // Forward API calls to the ASP.NET Core backend (see launchSettings.json)
    proxy: {
      '/api': 'http://localhost:5105',
    },
  },
  build: {
    // Production build is served by ASP.NET Core
    outDir: '../MediaBeaver.Server/wwwroot',
    emptyOutDir: true,
  },
})
