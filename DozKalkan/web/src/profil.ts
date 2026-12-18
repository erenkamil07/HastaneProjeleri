/**
 * Cihaz profili. Gerçek telefonda tek profil vardır ve her şey localStorage + IndexedDB'de kalıcıdır (sekme
 * kapansa da kuyruk kaybolmaz). Aynı tarayıcıda iki "telefon" denemek için adrese ?profil=2 eklenir: her profilin
 * oturumu, cihaz kimliği ve kuyruğu ayrıdır.
 */
export const PROFIL = (new URLSearchParams(location.search).get('profil') ?? '1').replace(/[^\w-]/g, '').slice(0, 16) || '1'

const onek = `dk:${PROFIL}:`
export const kv = {
  al: (a: string): string | null => localStorage.getItem(onek + a),
  yaz: (a: string, d: string) => localStorage.setItem(onek + a, d),
  sil: (a: string) => localStorage.removeItem(onek + a),
  json<T>(a: string): T | null {
    const v = kv.al(a)
    if (!v) return null
    try { return JSON.parse(v) as T } catch { return null }
  },
}
