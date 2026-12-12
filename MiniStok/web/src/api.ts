// MiniStok API istemcisi, oturum ve tipler. Enum'lar sunucudan metin olarak gelir.

export type Rol = 'Eczaci' | 'Hemsire' | 'Yonetici'
export type DepoTuru = 'Ana' | 'Servis'
export type RiskSeviyesi = 'Yok' | 'Orta' | 'Yuksek' | 'Kritik' | 'MiadiGecmis'
export type TalepDurumu = 'Bekliyor' | 'Karsilandi' | 'KismiKarsilandi' | 'Reddedildi'
export type HareketTuru = 'Giris' | 'Transfer' | 'Sarf' | 'Imha' | 'Iade'

export interface Depo { id: number; kod: string; ad: string; tur: DepoTuru }
export interface Malzeme {
  id: number; ad: string; gtin: string; tur: 'Ilac' | 'TibbiMalzeme'; birim: string; birimFiyat: number; itsTakipli: boolean
  sogukZincir: boolean; kritikStok: number; toplamStok: number; anaDepoStok: number
}
export interface StokSatiri {
  depoId: number; depo: string; partiId: number; malzemeId: number; malzeme: string; birim: string; lotNo: string; skt: string
  miktar: number; deger: number; itsTakipli: boolean; sogukZincir: boolean; kalanGun: number
}
export interface CikisKalemi { partiId: number; lotNo: string; skt: string; miktar: number }
export interface IslemSonucu { mesaj: string; kalemler: CikisKalemi[]; eksik: number; uyari?: string }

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
export interface Oturum { token: string; bitis: string; kullaniciAdi: string; adSoyad: string; rol: Rol; depoId?: number }
const ANAHTAR = 'stok-oturum'
const OLAY = 'stok-oturum-degisti'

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
    const v = (veri ?? {}) as { detail?: string; title?: string; kod?: string; ek?: unknown; errors?: Record<string, string[]> }
    const mesaj = v.errors ? Object.values(v.errors).flat().join(' ') : v.detail ?? v.title ?? `İstek başarısız (HTTP ${yanit.status})`
    throw new ApiHatasi(yanit.status, mesaj, v.kod, v.ek)
  }
  return veri as T
}

// ---------- Biçim ----------
export const tarih = (s: string) => new Date(s).toLocaleDateString('tr-TR')
export const tarihSaat = (s: string) =>
  new Date(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
export const sayi = (n?: number | null, ondalik = 0) =>
  n == null ? '—' : n.toLocaleString('tr-TR', { minimumFractionDigits: ondalik, maximumFractionDigits: ondalik })
export const tl = (n?: number | null) => (n == null ? '—' : `${sayi(n, 2)} ₺`)
export const sktSinifi = (kalanGun: number) => (kalanGun < 0 ? 'gecmis' : kalanGun <= 30 ? 'k30' : kalanGun <= 90 ? 'k90' : 'uzun')
export const kalanGunMetni = (g: number) => (g < 0 ? `${-g} gün geçti` : g === 0 ? 'bugün' : `${g} gün`)
export const talepDurumMetni: Record<TalepDurumu, string> = {
  Bekliyor: 'Bekliyor', Karsilandi: 'Karşılandı', KismiKarsilandi: 'Kısmi karşılandı', Reddedildi: 'Reddedildi',
}
export const hareketMetni: Record<HareketTuru, string> = { Giris: 'Giriş', Transfer: 'Transfer', Sarf: 'Sarf', Imha: 'İmha', Iade: 'İade' }
export const riskMetni: Record<RiskSeviyesi, string> = {
  Yok: 'Risk yok', Orta: 'Orta', Yuksek: 'Yüksek', Kritik: 'Kritik', MiadiGecmis: 'Miadı geçmiş',
}
/** Elle girişte GS karakteri yazılamaz; ekranda ⟨GS⟩ gösterilir, sunucu <GS> metnini de kabul eder. */
export const gsGoster = (k: string) => k.replaceAll('\u001d', '⟨GS⟩')
export const gsCevir = (k: string) => k.replaceAll('⟨GS⟩', '<GS>')
