import { Affix, Button, CloseButton, Group, Paper, Progress, Text } from '@mantine/core';
import { useLocation, useNavigate } from 'react-router';
import { guideSteps } from './onboarding';

// Підказки «Як спланувати день»: картка в кутку, яка не закриває сторінку — можна читати крок і одразу робити.
export function OnboardingCard({ step, onStep, onClose }: { step: number; onStep: (step: number) => void; onClose: () => void }) {
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const current = guideSteps[step];
  const isLast = step === guideSteps.length - 1;
  return (
    <Affix position={{ bottom: 20, right: 20 }} zIndex={150}>
      <Paper withBorder shadow="lg" p="md" w={360} maw="calc(100vw - 40px)" role="dialog" aria-label="Як спланувати день">
        <Group justify="space-between" wrap="nowrap">
          <Text size="xs" c="dimmed">Як спланувати день · крок {step + 1} з {guideSteps.length}</Text>
          <CloseButton size="sm" onClick={onClose} aria-label="Закрити підказки" />
        </Group>
        <Progress value={((step + 1) / guideSteps.length) * 100} size="xs" my={8} aria-label="Прогрес підказок" />
        <Text fw={600}>{current.title}</Text>
        <Text size="sm" mt={4}>{current.text}</Text>
        <Group justify="space-between" mt="md">
          <Button size="xs" variant="subtle" color="gray" disabled={step === 0} onClick={() => onStep(step - 1)}>Назад</Button>
          <Group gap="xs">
            {pathname !== current.path && (
              <Button size="xs" variant="light" onClick={() => navigate(current.path)}>Відкрити «{current.pathLabel}»</Button>
            )}
            <Button size="xs" onClick={() => (isLast ? onClose() : onStep(step + 1))}>{isLast ? 'Зрозуміло' : 'Далі'}</Button>
          </Group>
        </Group>
        {isLast && <Text size="xs" c="dimmed" mt={8}>Відкрити ці підказки знову — «Довідка» → «Як спланувати день».</Text>}
      </Paper>
    </Affix>
  );
}
