import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import { VitePWA } from 'vite-plugin-pwa'

// https://vite.dev/config/
export default defineConfig({
  plugins: [
    react(),
    // PWA кур'єра: застосунок встановлюється на телефон («На головний екран») і відкривається без інтернету.
    // Service worker кешує сам застосунок (HTML/JS/CSS/іконки) і плитки карти; маршрут на день зберігається
    // в localStorage (pages/courier/courierCache.ts), статуси без зв'язку — у черзі (offlineQueue.ts).
    VitePWA({
      registerType: 'autoUpdate',          // нова версія застосунку підхоплюється сама
      injectRegister: 'auto',
      includeAssets: ['favicon.ico', 'favicon.svg', 'apple-touch-icon-180x180.png'],
      manifest: {
        name: "RouteUA Кур'єр",
        short_name: 'RouteUA',
        description: "Маршрут кур'єра на день: зупинки, навігація, статуси доставок",
        lang: 'uk',
        start_url: '/courier',
        scope: '/',
        display: 'standalone',
        orientation: 'portrait',
        theme_color: '#4a62e8',
        background_color: '#ffffff',
        icons: [
          { src: 'pwa-64x64.png', sizes: '64x64', type: 'image/png' },
          { src: 'pwa-192x192.png', sizes: '192x192', type: 'image/png' },
          { src: 'pwa-512x512.png', sizes: '512x512', type: 'image/png' },
          { src: 'maskable-icon-512x512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' },
        ],
      },
      workbox: {
        globPatterns: ['**/*.{js,css,html,svg,png,ico}', '**/{inter,jetbrains-mono}-{latin,cyrillic}-wght-normal-*.woff2'],   // шрифти — теж офлайн
        maximumFileSizeToCacheInBytes: 5 * 1024 * 1024,
        navigateFallback: '/index.html',   // будь-яка сторінка застосунку відкривається офлайн
        runtimeCaching: [
          {
            // Плитки OpenStreetMap: раз побачені — доступні без інтернету (до 7 днів, до 500 штук).
            urlPattern: /^https:\/\/[abc]\.tile\.openstreetmap\.org\/.*/,
            handler: 'CacheFirst',
            options: {
              cacheName: 'osm-tiles',
              expiration: { maxEntries: 500, maxAgeSeconds: 7 * 24 * 60 * 60 },
              cacheableResponse: { statuses: [0, 200] },
            },
          },
        ],
      },
    }),
  ],
})
