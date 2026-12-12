// MiniNobet API istemcisi, oturum ve tipler. Enum'lar sunucudan metin olarak gelir.

export type Rol = 'Personel' | 'Sorumlu' | 'Yonetici'
export type Unvan = 'Asistan' | 'Uzman'
export type NobetTuru = 'Nobet' | 'Icap'
export type CizelgeDurumu = 'Taslak' | 'Yayinda' | 'Kapali'
export type TercihTuru = 'Istemiyor' | 'Istiyor'
export type IzinTuru = 'Yillik' | 'Rapor' | 'Kongre' | 'Mazeret'
export type TalepDurumu = 'Bekliyor' | 'Onaylandi' | 'Reddedildi'
export type DegisimDurumu = 'KarsiTarafBekliyor' | 'SorumluBekliyor' | 'Onaylandi' | 'Reddedildi' | 'IptalEdildi'

export interface Birim { id: number; kod: string; ad: string; kidemliGerekli: boolean; personel: number; gereksinimler: { tur: NobetTuru; unvan: Unvan; haftaIciAdet: number; haftaSonuAdet: number }[] }
export interface Ihlal { kod: string; sert: boolean; mesaj: string; gun?: number; kisiId?: number }

export class ApiHatasi extends Error {
  durum: number
  kod?: string
  ek?: unknown
  constructor(durum: number, mesaj: string, kod?: string, ek?: unknown) {
    super(mesaj)
    this.durum = durum
    this.kod = kod
    this.ek = ek
  }
}

// ---------- Oturum ----------
export interface Oturum { token: string; bitis: string; kullaniciAdi: string; adSoyad: string; rol: Rol; birimId?: number; personelId?: number }
const ANAHTAR = 'nobet-oturum'
const OLAY = 'nobet-oturum-degisti'

export function oturumAl(): Oturum | null {
  const ham = sessionStorage.getItem(ANAHTAR)
  if (!ham) return null
  const o = JSON.parse(ham) as Oturum
  if (new Date(o.bitis) <= new Date()) { sessionStorage.removeItem(ANAHTAR); return null }
  return o
}
function oturumAyarla(o: Oturum | null) {
  if (o) sessionStorage.setItem(ANAHTAR, JSON.stringify(o))
  else sessionStorage.removeItem(ANAHTAR)
  window.dispatchEvent(new Event(OLAY))
}
export const girisYap = async (k: string, s: string) =>
  oturumAyarla(await api<Oturum>('/api/auth/giris', { method: 'POST', body: { kullaniciAdi: k, sifre: s } }))
export const cikisYap = () => oturumAyarla(null)
export function oturumDinle(fn: () => void) {
  window.addEventListener(OLAY, fn)
  return () => window.removeEventListener(OLAY, fn)
}
export const rolVar = (...roller: Rol[]) => { const o = oturumAl(); return !!o && roller.includes(o.rol) }

export async function api<T>(yol: string, secenek: { method?: string; body?: unknown } = {}): Promise<T> {
  const oturum = oturumAl()
  const yanit = await fetch(yol, {
    method: secenek.method ?? 'GET',
    headers: { 'Content-Type': 'application/json', ...(oturum ? { Authorization: `Bearer ${oturum.token}` } : {}) },
    body: secenek.body === undefined ? undefined : JSON.stringify(secenek.body),
  })
  const metin = await yanit.text()
  const veri = metin ? JSON.parse(metin) : undefined
  if (yanit.status === 401 && oturum && !yol.endsWith('/giris')) cikisYap()
  if (!yanit.ok) {
    const v = (veri ?? {}) as { detail?: string; title?: string; kod?: string; errors?: Record<string, string[]> }
    const mesaj = v.errors ? Object.values(v.errors).flat().join(' ') : v.detail ?? v.title ?? `İstek başarısız (HTTP ${yanit.status})`
    throw new ApiHatasi(yanit.status, mesaj, v.kod, (v as { ek?: unknown }).ek)
  }
  return veri as T
}

// ---------- Biçim ----------
const d = (s: string) => new Date(s.length === 10 ? s + 'T00:00:00' : s)
export const tarih = (s: string) => d(s).toLocaleDateString('tr-TR')
export const gunAdi = (s: string) => d(s).toLocaleDateString('tr-TR', { weekday: 'short', day: '2-digit', month: '2-digit' })
export const uzunTarih = (s: string) => d(s).toLocaleDateString('tr-TR', { weekday: 'long', day: 'numeric', month: 'long' })
export const tarihSaat = (s: string) => d(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
export const sayi = (n?: number | null, ondalik = 0) =>
  n == null ? '—' : n.toLocaleString('tr-TR', { minimumFractionDigits: ondalik, maximumFractionDigits: ondalik })
export const ayAdi = (yil: number, ay: number) => new Date(yil, ay - 1, 1).toLocaleDateString('tr-TR', { month: 'long', year: 'numeric' })
export const iso = (t: Date) => { const x = new Date(t); x.setMinutes(x.getMinutes() - x.getTimezoneOffset()); return x.toISOString().slice(0, 10) }

export const turMetni: Record<NobetTuru, string> = { Nobet: 'Nöbet (24 saat)', Icap: 'İcap' }
export const durumMetni: Record<CizelgeDurumu, string> = { Taslak: 'Taslak', Yayinda: 'Yayında', Kapali: 'Kapandı' }
export const durumRozet: Record<CizelgeDurumu, string> = { Taslak: 'sari', Yayinda: 'yesil', Kapali: 'gri' }
export const izinMetni: Record<IzinTuru, string> = { Yillik: 'Yıllık izin', Rapor: 'Rapor', Kongre: 'Kongre', Mazeret: 'Mazeret' }
export const talepMetni: Record<TalepDurumu, string> = { Bekliyor: 'Bekliyor', Onaylandi: 'Onaylandı', Reddedildi: 'Reddedildi' }
export const degisimMetni: Record<DegisimDurumu, string> = {
  KarsiTarafBekliyor: 'Karşı taraf bekleniyor', SorumluBekliyor: 'Sorumlu onayı bekleniyor', Onaylandi: 'Onaylandı', Reddedildi: 'Reddedildi', IptalEdildi: 'İptal edildi',
}
export const degisimRozet: Record<DegisimDurumu, string> = { KarsiTarafBekliyor: 'sari', SorumluBekliyor: 'mavi', Onaylandi: 'yesil', Reddedildi: 'kirmizi', IptalEdildi: 'gri' }
