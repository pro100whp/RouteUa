import { useQuery } from '@tanstack/react-query';
import { Button, Card, Group, NumberInput, Radio, Stack, Text, Title } from '@mantine/core';
import { useForm } from '@mantine/form';
import { api } from '../../api/client';
import { useApiMutation } from '../../api/hooks';
import type { BalanceMode, BusinessSettings } from '../../api/types';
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
      balanceMode: settings.balanceMode,
      liftFloorThreshold: settings.liftFloorThreshold,
      liftWeightThresholdKg: settings.liftWeightThresholdKg,
      ratePerKm: settings.ratePerKm,
      ratePerDelivery: settings.ratePerDelivery,
      ratePerHour: settings.ratePerHour,
      fuelPricePerLiter: settings.fuelPricePerLiter,
    },
    validate: {
      liftFloorThreshold: (v) => (v >= 1 && v <= 50 ? null : 'Від 1 до 50'),
      liftWeightThresholdKg: (v) => (v >= 0 ? null : 'Не менше 0'),
    },
  });

  const save = useApiMutation((values: typeof form.values) => api<BusinessSettings>('/api/business/settings', { method: 'PUT', body: values }), {
    invalidate: ['business-settings'],
    success: 'Налаштування збережено',
  });

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack maw={640}>
        <Text c="dimmed" size="sm">{settings.name} · склад: {settings.depotAddress}</Text>

        <Card withBorder>
          <Title order={4} mb="xs">Розподіл замовлень між кур'єрами</Title>
          <Radio.Group value={form.values.balanceMode} onChange={(v) => form.setFieldValue('balanceMode', v as BalanceMode)}>
            <Stack gap="xs">
              <Radio value="Balanced" label="Рівномірно (за замовчуванням)"
                description="Після розподілу на мінімум кілометрів зупинки переносяться з найдовшого маршруту на коротші; пробіг може зрости щонайбільше на 15 %." />
              <Radio value="Economy" label="Економія" description="Лише мінімум кілометрів — маршрути можуть сильно відрізнятися за тривалістю." />
            </Stack>
          </Radio.Group>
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
        </Card>

        <Card withBorder>
          <Title order={4} mb={4}>Пальне</Title>
          <Text size="sm" c="dimmed" mb="xs">Для звіту «Економія»: скільки гривень зекономлено на пальному завдяки оптимізації.</Text>
          <NumberInput label="Ціна пального, ₴/л" min={0} max={1000} decimalScale={2} w={200} {...form.getInputProps('fuelPricePerLiter')} />
        </Card>

        <Group>
          <Button type="submit" loading={save.isPending}>Зберегти</Button>
        </Group>
      </Stack>
    </form>
  );
}
