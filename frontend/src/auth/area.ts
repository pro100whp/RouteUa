import { Roles } from './roles';

// Дві окремі частини застосунку з різними сесіями: офіс (диспетчер, власник, адмін) і кур'єр (/courier/…).
// Тому в одному браузері можна одночасно працювати диспетчером в одній вкладці й кур'єром в іншій.
export type AppArea = 'office' | 'courier';

// Частина визначається адресою під час відкриття сторінки; посилання між частинами перезавантажують сторінку (<a href>).
// Увага: /couriers — це довідник офісу, а не застосунок кур'єра.
export const area: AppArea = /^\/courier(\/|$)/.test(window.location.pathname) ? 'courier' : 'office';

export const loginPath = area === 'courier' ? '/courier/login' : '/login';

// Чи може людина з цією роллю працювати в цій частині.
export const isRoleAllowed = (role: string) => (role === Roles.Courier) === (area === 'courier');
