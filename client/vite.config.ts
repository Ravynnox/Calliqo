import { readFileSync } from 'node:fs'
import { Agent } from 'node:https'
import react from '@vitejs/plugin-react'
import type { ServerOptions } from 'vite'
import { defineConfig } from 'vitest/config'
import tailwindcss from '@tailwindcss/vite'
import { fileURLToPath } from 'node:url'

export default defineConfig(({ command, mode, isPreview }) => {
  const useLocalHttps =
    command === 'serve' &&
    mode !== 'test' &&
    !process.env.VITEST &&
    isPreview !== true

  let server: ServerOptions | undefined

  if (useLocalHttps) {
    const certificate = readFileSync(
      new URL('./.certs/localhost.pem', import.meta.url),
    )

    const privateKey = readFileSync(
      new URL('./.certs/localhost.key', import.meta.url),
    )

    const apiProxy = {
      target: 'https://localhost:7253',
      changeOrigin: false,
      secure: true,
      agent: new Agent({
        ca: certificate,
      }),
    }

    server = {
      host: 'localhost',
      port: 5173,
      strictPort: true,
      https: {
        cert: certificate,
        key: privateKey,
      },
      proxy: {
        '/api': apiProxy,
        '/auth': apiProxy,
        '/signin-oidc': apiProxy,
        '/signout-callback-oidc': apiProxy,
      },
    }
  }

  return {
    plugins: [react(), tailwindcss()],
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
    server,
    test: {
      environment: 'jsdom',
      setupFiles: ['./src/test/setup.ts'],
    },
  }
})