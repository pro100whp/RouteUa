import { useQuery } from '@tanstack/react-query';
import { Button, Card, Group, NumberInput, Slider, Stack, Switch, Text, Title } from '@mantine/core';
import { useForm } from '@mantine/form';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { BusinessSettings } from '../../api/types';
import { DataState } from '../../components/DataState';
import { PageHeader } from '../../components/PageHeader';

// Налаштування бізнесу (власник): режим розподілу маршрутів, правило «потрібен ліфт», тариф кур'єрів.
export function SettingsPage() {
  const settings = useQuery({ queryKey: ['business-settings'], queryFn: () => api<BusinessSettings>('/api/business/settings') });
  return (
    <>
      <PageHeader title="Налаштування бізнесу" />
      <DataState isLoading={settings.isLoading} error={settings.error} isEmpty={!settings.data}>
        {settings.data && <SettingsForm settings={settings.data} />}
      </DataState>
    </>
  );
}

function SettingsForm({ settings }: { settings: BusinessSettings }) {
  const form = useForm({
    initialValues: {
      balancePriority: settings.balancePriority,
      liftFloorThreshold: settings.liftFloorThreshold,
      liftWeightThresholdKg: settings.liftWeightThresholdKg,
      ratePerKm: settings.ratePerKm,
      ratePerDelivery: settings.ratePerDelivery,
      ratePerHour: settings.ratePerHour,
      ratePerFloorOnFoot: settings.ratePerFloorOnFoot,
      fuelPricePerLiter: settings.fuelPricePerLiter,
      autoConfirmRoadEvents: settings.autoConfirmRoadEvents,
      autoConfirmPercent: Math.round(settings.autoConfirmMinConfidence * 100),
    },
    validate: {
      liftFloorThreshold: (v) => (v >= 1 && v <= 50 ? null : 'Від 1 до 50'),
      liftWeightThresholdKg: (v) => (v >= 0 ? null : 'Не менше 0'),
    },
  });

  const save = useApiMutation((values: typeof form.values) => api<BusinessSettings>('/api/business/settings', {
    method: 'PUT',
    body: { ...values, autoConfirmMinConfidence: values.autoConfirmPercent / 100 },
  }), {
    invalidate: ['business-settings'],
    success: 'Налаштування збережено. Нові правила подіють з наступної побудови маршрутів.',
  });

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack maw={640}>
        <Text c="dimmed" size="sm">{settings.name} · склад: {settings.depotAddress}</Text>

        <Card withBorder>
          <Title order={4} mb={4}>Розподіл замовлень між кур'єрами</Title>
          <Text size="sm" c="dimmed" mb="md">
            Що важливіше, коли алгоритм ділить замовлення: щоб усі кур'єри були завантажені однаково (відносно своєї зміни) чи щоб пробіг був найменшим.
          </Text>
          <Slider
            min={0}
            max={100}
            step={5}
            label={(v) => (v === 0 ? 'лише менше км' : `рівномірність ${v}%`)}
            marks={[{ value: 0, label: 'Менше км' }, { value: 100, label: 'Рівномірно' }]}
            mb="xl"
            mx="lg"
            thumbLabel="Пріоритет рівномірності"
            {...form.getInputProps('balancePriority')}
          />
        </Card>

        <Card withBorder>
          <Title order={4} mb={4}>Правило «потрібен ліфт»</Title>
          <Text size="sm" c="dimmed" mb="xs">
            Замовлення з поверху не нижче порогу і вагою не менше порогу (у будинку з ліфтом) ставиться лише в час, коли за графіком є світло.
          </Text>
          <Group grow>
            <NumberInput label="З якого поверху" min={1} max={50} allowDecimal={false} {...form.getInputProps('liftFloorThreshold')} />
            <NumberInput label="Від якої ваги, кг" min={0} decimalScale={1} {...form.getInputProps('liftWeightThresholdKg')} />
          </Group>
        </Card>

        <Card withBorder>
          <Title order={4} mb="xs">Тариф оплати кур'єрів</Title>
          <Group grow>
            <NumberInput label="За км, ₴" min={0} decimalScale={2} {...form.getInputProps('ratePerKm')} />
            <NumberInput label="За доставку, ₴" min={0} decimalScale={2} {...form.getInputProps('ratePerDelivery')} />
            <NumberInput label="За годину, ₴" min={0} decimalScale={2} {...form.getInputProps('ratePerHour')} />
          </Group>
          <NumberInput mt="sm" w={280} label="Надбавка за поверх пішки, ₴" min={0} decimalScale={2} {...form.getInputProps('ratePerFloorOnFoot')}
            description="Коли важке замовлення несуть сходами, бо в будинку немає світла" />
        </Card>

        <Card withBorder>
          <Title order={4} mb={4}>Пальне</Title>
          <Text size="sm" c="dimmed" mb="xs">Для звіту «Економія»: скільки гривень зекономлено на пальному завдяки оптимізації.</Text>
          <NumberInput label="Ціна пального, ₴/л" min={0} max={1000} decimalScale={2} w={200} {...form.getInputProps('fuelPricePerLiter')} />
        </Card>

        <Card withBorder>
          <Title order={4} mb={4}>Дорожні події з Telegram</Title>
          <Text size="sm" c="dimmed" mb="sm">
            ШІ читає Telegram-канали й знаходить ДТП, затори, перекриття мостів. Зазвичай кожну подію підтверджує диспетчер, і лише тоді вона впливає на маршрути.
          </Text>
          <Switch label="Підтверджувати події автоматично" {...form.getInputProps('autoConfirmRoadEvents', { type: 'checkbox' })} />
          <NumberInput mt="sm" w={280} label="Якщо ШІ впевнений щонайменше на, %" min={0} max={100} allowDecimal={false}
            disabled={!form.values.autoConfirmRoadEvents} {...form.getInputProps('autoConfirmPercent')} />
          <Text size="xs" c="dimmed" mt={6}>
            Решту подій — менш певних або без розпізнаного місця — диспетчер, як і раніше, підтверджує сам. Автоматично підтверджену подію можна відхилити будь-коли.
          </Text>
        </Card>

        <Group>
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Group>
      </Stack>
    </form>
  );
}
