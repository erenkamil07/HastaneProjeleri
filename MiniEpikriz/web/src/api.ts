// MiniEpikriz API istemcisi, oturum ve tipler. Enum'lar sunucudan metin olarak gelir.

export type Rol = 'Hekim' | 'Asistan' | 'Yonetici'
export type Uretici = 'Kural' | 'Claude' | 'Hekim'
export type EpikrizDurumu = 'Taslak' | 'Onaylandi'
export type YatisDurumu = 'Yatan' | 'Taburcu'
export type Seviye = 'Hata' | 'Uyari' | 'Bilgi'

export interface Servis { id: number; kod: string; ad: string }
export interface YatisOzeti {
  id: number; protokolNo: string; hasta: string; cinsiyet: 'Kadin' | 'Erkek'; dogumTarihi: string; servis: string; sorumluHekim: string
  yatisZamani: string; taburcuZamani?: string; durum: YatisDurumu; sikayet: string; kesinTani?: string
  epikriz?: { id: number; durum: EpikrizDurumu; aktifSurum: number; onaylayan?: string; onayZamani?: string; hata: number; uyari: number }
}
export interface YatisDosyasi {
  id: number; protokolNo: string; hasta: string; cinsiyet: string; yas: number; servis: string; sorumluHekim: string
  yatisZamani: string; taburcuZamani?: string; durum: YatisDurumu; sikayet: string
  tanilar: { anahtar: string; icdKod: string; ad: string; tur: string }[]
  vitaller: { anahtar: string; zaman: string; ates: number; nabiz: number; sistolik: number; diastolik: number; spO2: number }[]
  labler: { anahtar: string; testKod: string; test: string; birim: string; refAlt?: number; refUst?: number; zaman: string; deger: number; yon: string }[]
  orderlar: { anahtar: string; ilac: string; doz: string; yol: string; siklik: string; baslangic: string; bitis?: string; taburcudaDevam: boolean }[]
  notlar: { anahtar: string; tur: string; zaman: string; yazar: string; metin: string }[]
  islemler: { anahtar: string; ad: string; zaman: string; sonuc: string }[]
}
export interface Cumle { metin: string; kaynaklar: string[]; yazan: Uretici }
export interface Bolum { kod: string; baslik: string; cumleler: Cumle[] }
export interface Bulgu { kod: string; seviye: Seviye; mesaj: string; bolum?: string; cumle?: number; kaynak?: string; oneri?: string }
export interface SurumOzeti { no: number; uretici: Uretici; olusturan: string; zaman: string; hata: number; uyari: number; degisimOrani: number; not?: string; ozet: string }
export interface Olgu { tur: string; zaman: string; etiket: string }
export interface Epikriz {
  id: number; yatisId: number; durum: EpikrizDurumu; aktifSurum: number; onaylayan?: string; onayZamani?: string
  surum: SurumOzeti; icerik: { bolumler: Bolum[] }; bulgular: Bulgu[]; olgular: Record<string, Olgu>; surumler: SurumOzeti[]; onaylanabilirMi: boolean
}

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
export interface Oturum { token: string; bitis: string; kullaniciAdi: string; adSoyad: string; rol: Rol; servisId?: number }
const ANAHTAR = 'epikriz-oturum'
const OLAY = 'epikriz-oturum-degisti'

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
/** Sunucu UTC zamanlarını "Z" olmadan döndürür (sürüm/onay zamanları); yerel saate çevirir. */
export const utc = (s: string) => (/(?:[zZ]|[+-]\d\d:\d\d)$/.test(s) ? s : s + 'Z')
export const tarih = (s: string) => d(s).toLocaleDateString('tr-TR')
export const tarihSaat = (s: string) => d(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })
export const kisaZaman = (s: string) => d(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
export const sayi = (n?: number | null, ondalik = 0) =>
  n == null ? '—' : n.toLocaleString('tr-TR', { minimumFractionDigits: ondalik, maximumFractionDigits: ondalik })

/** Gereksiz sıfırsız: 3,2 · 142 · 0,32 */
export const esnek = (n?: number | null) => (n == null ? '' : n.toLocaleString('tr-TR', { maximumFractionDigits: 2 }))

export const ureticiMetni: Record<Uretici, string> = { Kural: 'Kural üretici', Claude: 'Claude', Hekim: 'Hekim düzenlemesi' }
export const seviyeMetni: Record<Seviye, string> = { Hata: 'Hata', Uyari: 'Uyarı', Bilgi: 'Öneri' }
export const seviyeRozet: Record<Seviye, string> = { Hata: 'kirmizi', Uyari: 'sari', Bilgi: 'mavi' }
export const durumMetni: Record<EpikrizDurumu, string> = { Taslak: 'Taslak', Onaylandi: 'Onaylandı' }
