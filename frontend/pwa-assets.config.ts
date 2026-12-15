import { defineConfig, minimal2023Preset } from '@vite-pwa/assets-generator/config';

// Генерація PNG-іконок PWA і favicon.ico з public/pwa-icon.svg:  npx pwa-assets-generator
// Фон для maskable і apple-touch — індиго, як сама іконка (замість білого за замовчуванням).
const indigo = '#4a62e8';

export default defineConfig({
  preset: {
    ...minimal2023Preset,
    maskable: { ...minimal2023Preset.maskable, resizeOptions: { background: indigo } },
    apple: { ...minimal2023Preset.apple, resizeOptions: { background: indigo } },
  },
  images: ['public/pwa-icon.svg'],
});
