import { Avatar } from '@mantine/core';
import { courierColor } from '../pages/planning/planningUtils';

export function CourierAvatar({ courierId, name, size = 'sm' }: { courierId: number; name: string; size?: string | number }) {
  const initials = name.split(' ').slice(0, 2).map((part) => part[0]).join('');
  return (
    <Avatar size={size} radius="xl" styles={{ placeholder: { background: courierColor(courierId), color: '#fff', fontWeight: 600 } }} alt={name}>
      {initials}
    </Avatar>
  );
}
