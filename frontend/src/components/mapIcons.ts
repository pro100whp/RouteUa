import { divIcon } from 'leaflet';

// Маркери карти — HTML (divIcon): стандартні картинки Leaflet не потрібні.
// Малюнки — контури з того ж набору Tabler, що й іконки інтерфейсу (рядком, бо Leaflet приймає лише HTML).
const paths = {
  depot: 'M3 21v-13l9 -4l9 4v13M13 13h4v8h-10v-6h6M13 21v-9a1 1 0 0 0 -1 -1h-2a1 1 0 0 0 -1 1v3',
  truck: 'M5 17a2 2 0 1 0 4 0a2 2 0 1 0 -4 0M15 17a2 2 0 1 0 4 0a2 2 0 1 0 -4 0M5 17h-2v-11a1 1 0 0 1 1 -1h9v12m-4 0h6m4 0h2v-6h-8m0 -5h5l3 5',
  lift: 'M5 5a1 1 0 0 1 1 -1h12a1 1 0 0 1 1 1v14a1 1 0 0 1 -1 1h-12a1 1 0 0 1 -1 -1l0 -14M10 10l2 -2l2 2M10 14l2 2l2 -2',
  ban: 'M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0M5.7 5.7l12.6 12.6',
  cone: 'M4 20l16 0M9.4 10l5.2 0M7.8 15l8.4 0M6 20l5 -15h2l5 15',
};

export const glyph = (name: keyof typeof paths, size: number) =>
  `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="${paths[name]}"/></svg>`;

// Кольори, спільні для карт і легенди.
export const mapColors = { depot: '#1d2129', loose: '#7c8492', lift: '#a85f06', unknown: '#cf2f23', blocked: '#cf2f23', slow: '#a85f06', me: '#4a62e8' };

export const pinHtml = (color: string, content: string | number = '', style = '') =>
  `<div class="map-pin" style="background:${color};${style}">${content}</div>`;

export const pin = (html: string, size = 26) =>
  divIcon({ html, className: '', iconSize: [size, size], iconAnchor: [size / 2, size / 2], popupAnchor: [0, -size / 2] });

// Значок на кутку маркера: потрібен ліфт; «?» — графік світла невідомий.
export const liftTag = (isLightUnknown: boolean) =>
  `<span class="map-pin-tag" style="top:-9px;right:-9px;background:${isLightUnknown ? mapColors.unknown : mapColors.lift}">${isLightUnknown ? '?' : glyph('lift', 10)}</span>`;

export const depotIcon = pin(pinHtml(mapColors.depot, glyph('depot', 17), 'border-radius:8px'), 30);

export const courierIcon = (color: string) => pin(pinHtml('#fff', glyph('truck', 17), `color:${color};border:3px solid ${color}`), 32);
