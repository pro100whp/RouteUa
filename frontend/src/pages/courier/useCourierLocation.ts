import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from '../../api/client';

const SEND_EVERY_MS = 2 * 60 * 1000;

export type GeoPermission = 'unknown' | 'prompt' | 'granted' | 'denied' | 'unsupported';
export interface Position {
  latitude: number;
  longitude: number;
}

// Без інтернету позиція в чергу не ставиться — диспетчеру потрібна лише остання.
export function useCourierLocation(active: boolean) {
  const [permission, setPermission] = useState<GeoPermission>(initialPermission);
  const [position, setPosition] = useState<Position | null>(null);
  const latest = useRef<Position | null>(null);

  useEffect(() => {
    if (permission !== 'unknown') return;
    navigator.permissions.query({ name: 'geolocation' }).then(
      (status) => {
        setPermission(status.state);
        status.onchange = () => setPermission(status.state);
      },
      () => setPermission('prompt'),
    );
  }, [permission]);

  const enable = useCallback(() => {
    navigator.geolocation.getCurrentPosition(
      () => setPermission('granted'),
      (error) => setPermission(error.code === error.PERMISSION_DENIED ? 'denied' : 'granted'),
    );
  }, []);

  useEffect(() => {
    if (permission !== 'granted' || !active) return;
    let sentOpen = false;
    const watchId = navigator.geolocation.watchPosition(
      (p) => {
        const next = { latitude: p.coords.latitude, longitude: p.coords.longitude };
        latest.current = next;
        setPosition(next);
        if (!sentOpen) {
          sentOpen = true;
          send(next, 'AppOpen');
        }
      },
      () => {},
      { enableHighAccuracy: true, maximumAge: 30_000 },
    );
    const timer = setInterval(() => latest.current && send(latest.current, 'Periodic'), SEND_EVERY_MS);
    return () => {
      navigator.geolocation.clearWatch(watchId);
      clearInterval(timer);
    };
  }, [permission, active]);

  return { permission, position, enable, latest };
}

function send(position: Position, eventType: 'AppOpen' | 'Periodic') {
  if (!navigator.onLine) return;
  api('/api/courier/location', { method: 'POST', body: { ...position, eventType } }).catch(() => {});
}

// Без геолокації — 'unsupported'; без Permissions API (старий Safari) дізнатися заздалегідь не можна — 'prompt'.
function initialPermission(): GeoPermission {
  if (!('geolocation' in navigator)) return 'unsupported';
  return navigator.permissions ? 'unknown' : 'prompt';
}
