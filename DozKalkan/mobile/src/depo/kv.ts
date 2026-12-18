import Storage from 'expo-sqlite/kv-store';

/** Küçük anahtar-değer deposu (telefon: expo-sqlite kv-store). Web sürümü kv.web.ts. */
export const kv = {
  al: (anahtar: string): string | null => Storage.getItemSync(anahtar),
  yaz: (anahtar: string, deger: string) => Storage.setItemSync(anahtar, deger),
  sil: (anahtar: string) => { Storage.removeItemSync(anahtar); },
  json<T>(anahtar: string): T | null {
    const v = kv.al(anahtar);
    if (!v) return null;
    try { return JSON.parse(v) as T; } catch { return null; }
  },
};
