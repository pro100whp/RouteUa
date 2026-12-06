export type ActiveFilter = 'all' | 'active' | 'inactive';

// Чи підходить запис під фільтри (текст шукаємо в переданих полях без урахування регістру).
export function matchesFilters(fields: (string | null)[], isActive: boolean, search: string, active: ActiveFilter) {
  if (active === 'active' && !isActive) return false;
  if (active === 'inactive' && isActive) return false;
  const text = search.trim().toLowerCase();
  return !text || fields.some((field) => field?.toLowerCase().includes(text));
}
