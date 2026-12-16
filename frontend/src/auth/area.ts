import { Roles } from './roles';

export type AppArea = 'office' | 'courier';

// Увага: /couriers — це довідник офісу, а не застосунок кур'єра.
export const area: AppArea = /^\/courier(\/|$)/.test(window.location.pathname) ? 'courier' : 'office';

export const loginPath = area === 'courier' ? '/courier/login' : '/login';

export const isRoleAllowed = (role: string) => (role === Roles.Courier) === (area === 'courier');
