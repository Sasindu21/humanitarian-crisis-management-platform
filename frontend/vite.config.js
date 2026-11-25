
import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'
import { cwd } from 'node:process'

function stripCredentials(proxy) {
  proxy.on('proxyReq', (request) => {
    request.removeHeader('authorization')
    request.removeHeader('cookie')
  })
}

export default defineConfig(({ mode, command, isPreview }) => {
  const env = loadEnv(mode, cwd(), ['HUMANAID_', 'VITE_HUMANAID_'])
  const demoEnabled = command === 'serve' && !isPreview && env.VITE_HUMANAID_TRIAGE_DEMO === 'true'
  const proxy = {
    '^/api(?:/|$)': {
      target: env.HUMANAID_API_TARGET || 'http://localhost:5083',
      changeOrigin: true,
    },
  }

  if (demoEnabled) {
    proxy['^/triage-demo-api/requests(?:/|$)'] = {
      target: 'http://127.0.0.1:5098',
      changeOrigin: true,
      rewrite: (path) => path.replace('/triage-demo-api', '/api/demo'),
      configure: stripCredentials,
    }
  }

  return {
    plugins: [react()],
    server: { host: demoEnabled ? '127.0.0.1' : 'localhost', proxy },
  }
})
