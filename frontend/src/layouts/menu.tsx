import type { ReactNode } from 'react';
import { IconHome } from '@tabler/icons-react';
import { Roles } from '../auth/roles';

// Пункти бокового меню диспетчера/власника. roles — кому пункт видно.
export interface MenuItem {
  path: string;
  label: string;
  icon: ReactNode;
  roles: string[];
}

const office = [Roles.Owner, Roles.Dispatcher];

export const menuItems: MenuItem[] = [
  { path: '/', label: 'Сьогодні', icon: <IconHome size={18} />, roles: office },
];
