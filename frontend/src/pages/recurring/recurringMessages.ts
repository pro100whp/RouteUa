import type { RecurringGenerateResult, RecurringOrder, RecurringSaved } from '../../api/types';
import { formatDate, plural } from '../../utils/format';
import type { SuccessMessage } from '../../utils/notify';

const ordersWord = (count: number) => plural(count, 'замовлення', 'замовлення', 'замовлень');
const ordersLink = (date: string) => ({ to: `/orders?date=${date}`, label: 'Переглянути' });

// Після збереження шаблону: чи з'явилися вже замовлення на сьогодні / завтра.
export function savedMessage({ template, createdDates, existingDates }: RecurringSaved): SuccessMessage {
  if (createdDates.length > 0)
    return {
      text: `Шаблон збережено. Одразу створено замовлення на ${createdDates.map(formatDate).join(' і ')} (${template.customerName}).`,
      link: ordersLink(createdDates[0]),
    };
  if (!template.isActive) return { text: 'Шаблон на паузі: нових замовлень з нього не буде, вже створені лишаються.' };
  if (existingDates.length > 0)
    return {
      text: `Шаблон збережено. Замовлення на ${existingDates.map(formatDate).join(' і ')} вже було створено раніше — за потреби змініть його окремо.`,
      link: ordersLink(existingDates[0]),
    };
  return { text: `Шаблон збережено.${template.nextDate ? ` Найближча доставка — ${formatDate(template.nextDate)}.` : ''}` };
}

// Після «Створити на іншу дату»: скільки і для кого; якщо нічого — коли шаблони працюють.
export function generatedMessage({ date, created, alreadyExisted, customers }: RecurringGenerateResult, templates: RecurringOrder[]): SuccessMessage {
  const schedules = [...new Set(templates.filter((t) => t.isActive).map((t) => t.scheduleText))].join('; ');
  if (created > 0) {
    const names = customers.length <= 3 ? customers.join(', ') : `${customers.slice(0, 3).join(', ')} та ще ${customers.length - 3}`;
    return { text: `Створено ${created} ${ordersWord(created)} на ${formatDate(date)} (${names}).`, link: ordersLink(date) };
  }
  return alreadyExisted > 0
    ? { text: `На ${formatDate(date)} усі регулярні замовлення вже створено: ${alreadyExisted}.`, link: ordersLink(date) }
    : { text: `На ${formatDate(date)} регулярних доставок немає: ${schedules ? `шаблони працюють — ${schedules}` : 'усі шаблони на паузі'}.` };
}
