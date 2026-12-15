import { Alert, Button, Group, Modal, Stack, Text } from '@mantine/core';
import { IconArrowBackUp, IconRoute } from '@tabler/icons-react';
import type { PlanningDay } from '../../api/types';
import { todayIso } from '../../utils/format';
import { ReplanButton } from './ReplanModal';

// Діалог замість помилки «План уже відправлено кур'єрам»: сторінка показувала застарілий стан
// (план відправили з іншої вкладки або відповідь сервера не дійшла). Показуємо, що насправді, і що з цим можна зробити.
export function PlanStateDialog({ message, day, isBusy, onRecall, onRecallAndRebuild, onClose }: {
  message: string;
  day: PlanningDay | undefined;   // свіжі дані дня, щойно перезавантажені
  isBusy: boolean;
  onRecall: () => void;
  onRecallAndRebuild: () => void;
  onClose: () => void;
}) {
  const plan = day?.plan ?? null;
  const isToday = day?.date === todayIso();
  return (
    <Modal opened onClose={onClose} title={message} size="lg">
      <Stack gap="sm">
        {!plan || plan.status === 'Draft' ? (
          <Text>Сторінку оновлено — тепер на ній актуальний стан плану. Спробуйте ще раз.</Text>
        ) : plan.status === 'Completed' ? (
          <Text>Усі кур'єри вже завершили маршрути цього дня. Підсумки — на сторінці «Звіти».</Text>
        ) : plan.canRecall ? (
          <Text>
            Маршрути вже в телефонах кур'єрів, але ніхто ще не почав доставку. План можна повернути в чернетку —
            змінити або перебудувати — і відправити знову.
          </Text>
        ) : (
          <Alert color="orange" variant="light">
            Кур'єри вже почали маршрути, тому план у чернетку не повернеш.
            {isToday ? ' Щоб розподілити недоставлене заново — «Перепланувати залишок дня».' : ''}
          </Alert>
        )}
        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onClose}>Залишити як є</Button>
          {plan?.status === 'Dispatched' && plan.canRecall && (
            <>
              <Button variant="light" leftSection={<IconArrowBackUp size={16} />} loading={isBusy} onClick={onRecall}>Повернути в чернетку</Button>
              <Button leftSection={<IconRoute size={16} />} loading={isBusy} onClick={onRecallAndRebuild}>Повернути і перебудувати</Button>
            </>
          )}
          {plan?.status === 'Dispatched' && !plan.canRecall && isToday && day && (
            <ReplanButton date={day.date} routes={plan.routes} onDone={onClose} />
          )}
        </Group>
      </Stack>
    </Modal>
  );
}
