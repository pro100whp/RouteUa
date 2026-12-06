import type { ReactNode } from 'react';
import { Button, Group, Modal, Text } from '@mantine/core';

// Вікно підтвердження небезпечної дії (видалити, скасувати).
export function ConfirmModal({ title, message, confirmLabel, onConfirm, onClose, isLoading, children }: {
  title: string;
  message: string;
  confirmLabel: string;
  onConfirm: () => void;
  onClose: () => void;
  isLoading?: boolean;
  children?: ReactNode;
}) {
  return (
    <Modal opened onClose={onClose} title={title}>
      <Text mb="md">{message}</Text>
      {children}
      <Group justify="flex-end" mt="md">
        <Button variant="default" onClick={onClose}>Ні</Button>
        <Button color="red" onClick={onConfirm} loading={isLoading}>{confirmLabel}</Button>
      </Group>
    </Modal>
  );
}
