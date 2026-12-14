import type { ReactNode } from 'react';
import {
  IconBike,
  IconBuildingSkyscraper,
  IconFileImport,
  IconHome,
  IconPackage,
  IconTruck,
  IconUsers,
  IconClipboardList,
  IconRoute,
  IconSettings,
  IconRoadOff,
  IconBrandTelegram,
  IconBulbOff,
  IconReportAnalytics,
  IconCash,
  IconRepeat,
  IconBell,
  IconHelpCircle,
} from '@tabler/icons-react';
import { Roles } from '../auth/roles';

// Пункти бокового меню офісу, за групами. roles — кому пункт видно.
export interface MenuItem {
  path: string;
  label: string;
  about: string;                  // для кого й навіщо розділ: (?) біля заголовка сторінки і «Довідка»
  icon: ReactNode;
  roles: string[];
  counter?: 'events' | 'attention';   // лічильник поруч із пунктом: нові дорожні події / замовлення, які чекають рішення
  hasDate?: boolean;              // сторінка показує день, вибраний у верхній панелі
}

const office = [Roles.Owner, Roles.Dispatcher];
const ownerOnly = [Roles.Owner];
const officeAndAdmin = [Roles.Owner, Roles.Dispatcher, Roles.PlatformAdmin];

export interface MenuGroup { title: string; items: MenuItem[] }

export const menuGroups: MenuGroup[] = [
  {
    title: 'Операції',
    items: [
      { path: '/', label: 'Сьогодні', icon: <IconHome size={18} />, roles: office,
        about: "Як ідуть маршрути просто зараз: де кур'єри, що вже доставлено і що пішло не так. Сторінка оновлюється сама." },
      { path: '/planning', label: 'Планування', icon: <IconRoute size={18} />, roles: office, counter: 'attention', hasDate: true,
        about: "Розподіл замовлень між кур'єрами на день: маршрути, ручні правки й відправлення кур'єрам у телефон." },
      { path: '/orders', label: 'Замовлення', icon: <IconClipboardList size={18} />, roles: office, hasDate: true,
        about: "Усі замовлення на вибрану дату. Тут їх додають, змінюють, скасовують і дивляться історію." },
      { path: '/recurring-orders', label: 'Регулярні', icon: <IconRepeat size={18} />, roles: office,
        about: "Шаблони для клієнтів, які замовляють постійно (щотижня, у певні дні). Щовечора о 18:00 система сама створює з них замовлення на завтра." },
      { path: '/orders/import', label: 'Імпорт замовлень', icon: <IconFileImport size={18} />, roles: office,
        about: "Завантаження багатьох замовлень одразу з файлу Excel або CSV. Перед збереженням система перевірить кожен рядок." },
      { path: '/outages', label: 'Відключення світла', icon: <IconBulbOff size={18} />, roles: office, hasDate: true,
        about: "Коли в будинках клієнтів не буде світла. Без світла не працює ліфт, тому важкі замовлення на високі поверхи ставлять на інший час." },
      { path: '/road-events', label: 'Дорожні події', icon: <IconRoadOff size={18} />, roles: officeAndAdmin, counter: 'events',
        about: "ДТП, затори й перекриті мости. Підтверджені події враховуються, коли складаються маршрути." },
    ],
  },
  {
    title: 'Довідники',
    items: [
      { path: '/customers', label: 'Клієнти', icon: <IconUsers size={18} />, roles: office,
        about: "Клієнти: телефони, адреси, підключення сповіщень у Telegram." },
      { path: '/addresses', label: 'Адреси', icon: <IconBuildingSkyscraper size={18} />, roles: office,
        about: "Будинки, куди ви возите: поверхи, ліфт, берег Дніпра. Від цього залежить, чи потрібне світло для доставки." },
      { path: '/couriers', label: "Кур'єри", icon: <IconBike size={18} />, roles: ownerOnly,
        about: "Кур'єри, їхні звичайні години роботи, машини й логіни для застосунку." },
      { path: '/vehicles', label: 'Транспорт', icon: <IconTruck size={18} />, roles: ownerOnly,
        about: "Машини й велосипеди: скільки кілограмів і бутлів вміщують. Система не дасть перевантажити транспорт." },
      { path: '/products', label: 'Товари', icon: <IconPackage size={18} />, roles: ownerOnly,
        about: "Що ви доставляєте: вага й ціна. За вагою рахується завантаження машин." },
    ],
  },
  {
    title: 'Аналітика',
    items: [
      { path: '/reports', label: 'Звіти', icon: <IconReportAnalytics size={18} />, roles: office,
        about: "Підсумки за період: чи встигаємо вчасно, хто скільки працював, скільки зекономлено на кілометрах." },
      { path: '/payouts', label: "Виплати кур'єрам", icon: <IconCash size={18} />, roles: office,
        about: "Скільки нараховано кур'єрам за завершені маршрути і що ще не виплачено." },
      { path: '/notifications', label: 'Журнал сповіщень', icon: <IconBell size={18} />, roles: office, hasDate: true,
        about: "Які повідомлення отримали клієнти: час доставки й «кур'єр уже поруч»." },
    ],
  },
  {
    title: 'Система',
    items: [
      { path: '/settings', label: 'Налаштування', icon: <IconSettings size={18} />, roles: ownerOnly,
        about: "Правила планування, тариф кур'єрів, ціна пального, автоматичне підтвердження дорожніх подій." },
      { path: '/admin', label: 'Telegram-канали', icon: <IconBrandTelegram size={18} />, roles: [Roles.PlatformAdmin],
        about: "Telegram-канали, з яких система дізнається про ДТП, затори й перекриття доріг." },
      { path: '/help', label: 'Довідка', icon: <IconHelpCircle size={18} />, roles: officeAndAdmin,
        about: "Як спланувати день, що робить кожен розділ і що означають слова на сторінках." },
    ],
  },
];

export const menuItems = menuGroups.flatMap((group) => group.items);
