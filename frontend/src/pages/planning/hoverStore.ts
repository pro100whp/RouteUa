import { useSyncExternalStore } from 'react';

// Окреме сховище замість useState: під час наведення перемальовується лише сама зупинка, а не вся сторінка.
let hovered: number | null = null;
const listeners = new Set<() => void>();

export function setHovered(orderId: number | null) {
  if (hovered === orderId) return;
  hovered = orderId;
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => { listeners.delete(listener); };
}

export const useIsHovered = (orderId: number) => useSyncExternalStore(subscribe, () => hovered === orderId);

export const useHovered = () => useSyncExternalStore(subscribe, () => hovered);

export const hoverProps = (orderId: number) => ({
  onMouseEnter: () => setHovered(orderId),
  onMouseLeave: () => setHovered(null),
  onFocus: () => setHovered(orderId),
  onBlur: () => setHovered(null),
});
