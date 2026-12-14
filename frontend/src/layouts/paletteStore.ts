import { createSpotlight } from '@mantine/spotlight';

// Сховище палітри команд: відкрити її можна звідусіль (кнопка «Знайти…», Ctrl+K).
export const [paletteStore, palette] = createSpotlight();
export const openCommandPalette = () => palette.open();
