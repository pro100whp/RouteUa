import type { OrderListItem, PlanExplanation } from '../../api/types';

// «Не розміщено» — за причинами: людський заголовок, що це означає і що найчастіше допомагає.
export interface UnplacedGroup {
  key: 'light' | 'window' | 'time' | 'capacity' | 'removed';
  title: string;
  advice: string;
}

const groups: UnplacedGroup[] = [
  { key: 'light', title: 'Немає світла для ліфта', advice: 'Важке замовлення на високий поверх, а ліфт не працюватиме. Перенесіть на час зі світлом або дозвольте нести пішки.' },
  { key: 'window', title: 'Вікно клієнта не підходить', advice: 'Жоден кур\'єр не встигає саме в цей час. Подзвоніть клієнту і змініть вікно або дату.' },
  { key: 'capacity', title: 'Не вміщується в транспорт', advice: 'Замовлення завелике для вільних машин. Увімкніть більшу машину в «Хто працює» або розділіть замовлення.' },
  { key: 'time', title: 'Кур\'єри не встигають за зміну', advice: 'Додайте кур\'єра, подовжте зміну або перенесіть на інший день.' },
  { key: 'removed', title: 'Прибрано вручну', advice: 'Ви самі прибрали ці замовлення з маршрутів — алгоритм їх не чіпає, доки не повернете.' },
];

function groupOf(order: OrderListItem, reason: PlanExplanation | undefined, isRemoved: boolean): UnplacedGroup['key'] {
  if (isRemoved) return 'removed';
  if (reason?.kind === 'Outage') return 'light';
  if (reason?.kind === 'Capacity') return 'capacity';
  return order.windowFrom || order.windowTo ? 'window' : 'time';
}

export interface UnplacedItem {
  order: OrderListItem;
  reason: PlanExplanation | undefined;
}

// Лише непорожні групи, у сталому порядку.
export function groupUnplaced(orders: OrderListItem[], explanations: PlanExplanation[], removedIds: Set<number>) {
  const items = orders.map((order) => {
    const reason = explanations.find((e) => e.orderId === order.id && e.kind !== 'CourierCheck');
    return { order, reason, key: groupOf(order, reason, removedIds.has(order.id)) };
  });
  return groups
    .map((group) => ({ ...group, items: items.filter((i) => i.key === group.key) }))
    .filter((group) => group.items.length > 0);
}
