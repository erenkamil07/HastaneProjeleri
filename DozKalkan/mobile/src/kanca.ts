import { useEffect, useState } from 'react';
import { useDurum } from './durum';

/** Sunucu saatine hizalanmış "şimdi" (ms); verilen aralıkla yenilenir. */
export function useSimdi(aralikMs = 1000): number {
  const { saatFarkiMs } = useDurum();
  const [n, setN] = useState(() => Date.now());
  useEffect(() => {
    const t = setInterval(() => setN(Date.now()), aralikMs);
    return () => clearInterval(t);
  }, [aralikMs]);
  return n + saatFarkiMs;
}
