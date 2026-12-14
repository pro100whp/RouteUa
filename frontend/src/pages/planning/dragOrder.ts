import { useState, type DragEvent } from 'react';

// Перетягування замовлень (звичайний HTML5 drag&drop): з «Не розміщено» на картку кур'єра, між кур'єрами, у межах маршруту.
// Яке замовлення тягнемо — окремою змінною: під час наведення браузер не дає прочитати dataTransfer.
let dragged: number | null = null;

export function dragSource(orderId: number, enabled: boolean) {
  if (!enabled) return {};
  return {
    draggable: true,
    onDragStart: (event: DragEvent) => {
      dragged = orderId;
      event.dataTransfer.setData('text/plain', String(orderId));
      event.dataTransfer.effectAllowed = 'move';
      event.stopPropagation();
    },
    onDragEnd: () => { dragged = null; },
  };
}

// Місце, куди можна кинути замовлення. over — номер замовлення, яке зараз над цим місцем (для підсвітки й підказки).
export function useDropTarget(onDrop: (orderId: number, event: DragEvent) => void, enabled: boolean) {
  const [over, setOver] = useState<number | null>(null);
  if (!enabled) return { over: null, props: {} };
  return {
    over,
    props: {
      onDragOver: (event: DragEvent) => {
        if (dragged == null) return;
        event.preventDefault();
        event.stopPropagation();
        if (over !== dragged) setOver(dragged);
      },
      onDragLeave: (event: DragEvent) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) setOver(null);
      },
      onDrop: (event: DragEvent) => {
        if (dragged == null) return;
        event.preventDefault();
        event.stopPropagation();
        setOver(null);
        onDrop(dragged, event);
        dragged = null;
      },
    },
  };
}
