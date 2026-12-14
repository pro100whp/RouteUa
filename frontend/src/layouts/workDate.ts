import { createContext, useContext } from 'react';

// Робоча дата офісу — вибирається у верхній панелі й спільна для «Планування», «Замовлень», «Світла» і «Сповіщень»:
// перейшли між розділами — день той самий.
export const WorkDateContext = createContext<{ date: string; setDate: (date: string) => void }>({ date: '', setDate: () => {} });
export const useWorkDate = () => useContext(WorkDateContext);
