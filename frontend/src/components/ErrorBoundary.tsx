import { Component, type ReactNode } from 'react';
import { Alert, Button, Group, Text } from '@mantine/core';

// Межа помилок: якщо частина екрана впала з помилкою, замість білої сторінки показуємо пояснення, а меню працює далі.
export class ErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  componentDidCatch(error: unknown) {
    console.error('Помилка на сторінці', error);
  }

  render() {
    if (!this.state.failed) return this.props.children;
    return (
      <Alert color="red" title="Ця частина сторінки не змогла відкритися" m="md">
        <Text size="sm">Ваші дані не постраждали. Спробуйте ще раз; якщо не допоможе — оновіть сторінку.</Text>
        <Group gap="xs" mt="sm">
          <Button size="xs" color="red" onClick={() => this.setState({ failed: false })}>Спробувати ще</Button>
          <Button size="xs" variant="default" onClick={() => window.location.reload()}>Оновити сторінку</Button>
        </Group>
      </Alert>
    );
  }
}
