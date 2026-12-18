/**
 * Web önizlemesi: her sekme ayrı bir "telefon" olsun diye sessionStorage (videoda iki sekme = iki cihaz).
 * kv-store burada yüklenmez; ortak bir SQLite dosyası açıp sekmeleri çakıştırırdı.
 */
export const kv = {
  al: (anahtar: string): string | null => sessionStorage.getItem('dk:' + anahtar),
  yaz: (anahtar: string, deger: string) => sessionStorage.setItem('dk:' + anahtar, deger),
  sil: (anahtar: string) => sessionStorage.removeItem('dk:' + anahtar),
  json<T>(anahtar: string): T | null {
    const v = kv.al(anahtar);
    if (!v) return null;
    try { return JSON.parse(v) as T; } catch { return null; }
  },
};
