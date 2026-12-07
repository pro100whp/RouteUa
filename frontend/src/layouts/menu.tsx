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
} from '@tabler/icons-react';
import { Roles } from '../auth/roles';

// Пункти бокового меню диспетчера/власника. roles — кому пункт видно.
export interface MenuItem {
  path: string;
  label: string;
  icon: ReactNode;
  roles: string[];
}

const office = [Roles.Owner, Roles.Dispatcher];
const ownerOnly = [Roles.Owner];

export const menuItems: MenuItem[] = [
  { path: '/', label: 'Сьогодні', icon: <IconHome size={18} />, roles: office },
  { path: '/orders', label: 'Замовлення', icon: <IconClipboardList size={18} />, roles: office },
  { path: '/planning', label: 'Планування', icon: <IconRoute size={18} />, roles: office },
  { path: '/orders/import', label: 'Імпорт замовлень', icon: <IconFileImport size={18} />, roles: office },
  { path: '/customers', label: 'Клієнти', icon: <IconUsers size={18} />, roles: office },
  { path: '/addresses', label: 'Адреси (будинки)', icon: <IconBuildingSkyscraper size={18} />, roles: office },
  { path: '/couriers', label: "Кур'єри", icon: <IconBike size={18} />, roles: ownerOnly },
  { path: '/vehicles', label: 'Транспорт', icon: <IconTruck size={18} />, roles: ownerOnly },
  { path: '/products', label: 'Товари', icon: <IconPackage size={18} />, roles: ownerOnly },
  { path: '/settings', label: 'Налаштування', icon: <IconSettings size={18} />, roles: ownerOnly },
];
