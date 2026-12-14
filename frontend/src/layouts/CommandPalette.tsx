import { useState } from 'react';
import { useNavigate } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Group, Text } from '@mantine/core';
import { useDebouncedValue } from '@mantine/hooks';
import { Spotlight } from '@mantine/spotlight';
import { IconClipboardList, IconSearch, IconUser } from '@tabler/icons-react';
import { api } from '../api/client';
import type { CustomerListItem, OrderListItem } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { StatusBadge } from '../components/Badges';
import { formatDate } from '../utils/format';
import { paletteStore } from './paletteStore';
import { menuItems } from './menu';

// Палітра команд (Ctrl+K): перейти на сторінку, знайти замовлення за номером чи клієнтом (за всі дати), знайти клієнта.
export function CommandPalette() {
  const { user } = useAuth();
  const navigate = useNavigate();
  const [query, setQuery] = useState('');
  const [debounced] = useDebouncedValue(query.trim().replace(/^№/, ''), 250);
  const canSearch = debounced.length > 1 || /^\d+$/.test(debounced);

  const pages = menuItems.filter((item) => user && item.roles.includes(user.role)
    && `${item.label} ${item.about}`.toLowerCase().includes(query.trim().toLowerCase()));
  const orders = useQuery({
    queryKey: ['orders', 'palette', debounced],
    queryFn: () => api<OrderListItem[]>(`/api/orders?allDates=true&search=${encodeURIComponent(debounced)}`),
    enabled: canSearch,
  });
  const customers = useQuery({
    queryKey: ['customers', debounced],
    queryFn: () => api<CustomerListItem[]>(`/api/customers?search=${encodeURIComponent(debounced)}`),
    enabled: canSearch,
  });
  const foundOrders = canSearch ? (orders.data ?? []).slice(0, 6) : [];
  const foundCustomers = canSearch ? (customers.data ?? []).slice(0, 5) : [];
  const isEmpty = pages.length + foundOrders.length + foundCustomers.length === 0;

  return (
    // «л» — та сама клавіша K в українській розкладці
    <Spotlight.Root store={paletteStore} query={query} onQueryChange={setQuery} shortcut={['mod + K', 'mod + л']} scrollable maxHeight={460} size={600}>
      <Spotlight.Search placeholder="Сторінка, № замовлення, клієнт, телефон, вулиця…" leftSection={<IconSearch size={18} />} />
      <Spotlight.ActionsList>
        {foundOrders.length > 0 && (
          <Spotlight.ActionsGroup label="Замовлення">
            {foundOrders.map((order) => (
              <Spotlight.Action key={order.id} onClick={() => navigate(`/orders?date=${order.deliveryDate}&order=${order.id}`)} leftSection={<IconClipboardList size={18} />}>
                <Group justify="space-between" wrap="nowrap">
                  <div style={{ minWidth: 0 }}>
                    <Text size="sm" truncate><span className="mono">№{order.id}</span> · {order.customerName}</Text>
                    <Text size="xs" c="dimmed" truncate>{formatDate(order.deliveryDate)} · {order.street}, {order.house}</Text>
                  </div>
                  <StatusBadge code={order.statusCode} size="sm" />
                </Group>
              </Spotlight.Action>
            ))}
          </Spotlight.ActionsGroup>
        )}
        {foundCustomers.length > 0 && (
          <Spotlight.ActionsGroup label="Клієнти">
            {foundCustomers.map((customer) => (
              <Spotlight.Action key={customer.id} label={customer.fullName} description={`${customer.phone}${customer.defaultAddress ? ` · ${customer.defaultAddress}` : ''}`}
                onClick={() => navigate(`/customers?customer=${customer.id}`)} leftSection={<IconUser size={18} />} />
            ))}
          </Spotlight.ActionsGroup>
        )}
        {pages.length > 0 && (
          <Spotlight.ActionsGroup label="Сторінки">
            {pages.map((item) => (
              <Spotlight.Action key={item.path} label={item.label} description={item.about} leftSection={item.icon} onClick={() => navigate(item.path)} />
            ))}
          </Spotlight.ActionsGroup>
        )}
        {isEmpty && <Spotlight.Empty>{orders.isFetching || customers.isFetching ? 'Шукаємо…' : 'Нічого не знайдено. Спробуйте номер замовлення, частину імені або останні цифри телефону.'}</Spotlight.Empty>}
      </Spotlight.ActionsList>
    </Spotlight.Root>
  );
}
