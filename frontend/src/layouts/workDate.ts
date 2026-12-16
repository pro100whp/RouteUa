import { createContext, useContext } from 'react';

export const WorkDateContext = createContext<{ date: string; setDate: (date: string) => void }>({ date: '', setDate: () => {} });
export const useWorkDate = () => useContext(WorkDateContext);
