// Ролі — ті самі коди, що в БД (Roles.Code) і в JWT.
export const Roles = {
  PlatformAdmin: 'PlatformAdmin',
  Owner: 'Owner',
  Dispatcher: 'Dispatcher',
  Courier: 'Courier',
} as const;

export type Role = (typeof Roles)[keyof typeof Roles];

// Куди вести користувача після входу — залежно від ролі.
export function homePathFor(role: string): string {
  switch (role) {
    case Roles.Courier:
      return '/courier';
    case Roles.PlatformAdmin:
      return '/admin';
    default:
      return '/';
  }
}
