// MiniRandevu API istemcisi, oturum ve tipler. Enum'lar sunucudan metin olarak gelir.

export type Rol = 'Sekreter' | 'Yonetici'
export type Kanal = 'Mhrs' | 'Telefon' | 'Gise' | 'Kontrol' | 'Ek'
export type Durum = 'Planli' | 'Geldi' | 'Gelmedi' | 'IptalHasta' | 'IptalKurum'
export type HatirlatmaTuru = 'Sms' | 'Arama'
export type HatirlatmaSonucu = 'Gonderildi' | 'Onayladi' | 'IptalEtti' | 'Ulasilamadi'
export type RiskBandi = 'Dusuk' | 'Orta' | 'Yuksek' | 'CokYuksek'
export type Aksiyon = 'Yok' | 'SmsOnay' | 'Arama' | 'AramaVeEk'

export interface Neden { ozellik: string; metin: string; katki: number }
export interface Tahmin { risk: number; bant: RiskBandi; aksiyon: Aksiyon; artiran: Neden[]; azaltan: Neden[] }
export interface HatirlatmaKaydi { tur: HatirlatmaTuru; sonuc: HatirlatmaSonucu; zaman: string; kullanici: string; not?: string }
export interface Poliklinik { id: number; kod: string; ad: string; doktorlar: { id: number; adSoyad: string; slotDakika: number }[] }

export class ApiHatasi extends Error {
  durum: number
  kod?: string
  constructor(durum: number, mesaj: string, kod?: string) {
    super(mesaj)
    this.durum = durum
    this.kod = kod
  }
}

// ---------- Oturum ----------
export interface Oturum { token: string; bitis: string; kullaniciAdi: string; adSoyad: string; rol: Rol; poliklinikId?: number }
const ANAHTAR = 'randevu-oturum'
const OLAY = 'randevu-oturum-degisti'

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
    throw new ApiHatasi(yanit.status, mesaj, v.kod)
  }
  return veri as T
}

// ---------- Biçim ----------
export const tarih = (s: string) => new Date(s.length === 10 ? s + 'T00:00:00' : s).toLocaleDateString('tr-TR')
export const gunAdi = (s: string) => new Date(s.length === 10 ? s + 'T00:00:00' : s).toLocaleDateString('tr-TR', { weekday: 'short', day: '2-digit', month: '2-digit' })
export const saat = (s: string) => s.slice(11, 16)
export const tarihSaat = (s: string) =>
  new Date(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
export const sayi = (n?: number | null, ondalik = 0) =>
  n == null ? '—' : n.toLocaleString('tr-TR', { minimumFractionDigits: ondalik, maximumFractionDigits: ondalik })
export const yuzde = (n?: number | null, ondalik = 0) => (n == null ? '—' : `%${sayi(n * 100, ondalik)}`)
export const bugunIso = () => { const d = new Date(); d.setMinutes(d.getMinutes() - d.getTimezoneOffset()); return d.toISOString().slice(0, 10) }

export const kanalMetni: Record<Kanal, string> = { Mhrs: 'MHRS', Telefon: 'Telefon', Gise: 'Gişe', Kontrol: 'Kontrol', Ek: 'Ek (kapasite üstü)' }
export const durumMetni: Record<Durum, string> = { Planli: 'Planlı', Geldi: 'Geldi', Gelmedi: 'Gelmedi', IptalHasta: 'İptal (hasta)', IptalKurum: 'İptal (kurum)' }
export const bantMetni: Record<RiskBandi, string> = { Dusuk: 'Düşük', Orta: 'Orta', Yuksek: 'Yüksek', CokYuksek: 'Çok yüksek' }
export const aksiyonMetni: Record<Aksiyon, string> = { Yok: 'Standart SMS yeterli', SmsOnay: 'SMS ile onay iste', Arama: 'Telefonla ara', AramaVeEk: 'Ara + ek randevu adayı' }
export const sonucMetni: Record<HatirlatmaSonucu, string> = { Gonderildi: 'gönderildi', Onayladi: 'onayladı', IptalEtti: 'iptal etti', Ulasilamadi: 'ulaşılamadı' }
export const bant = (p: number): RiskBandi => (p >= 0.5 ? 'CokYuksek' : p >= 0.3 ? 'Yuksek' : p >= 0.15 ? 'Orta' : 'Dusuk')
