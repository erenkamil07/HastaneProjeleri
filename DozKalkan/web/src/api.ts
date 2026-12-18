// DozKalkan panel API istemcisi ve tipler. Enum'lar sunucudan metin olarak gelir.

export type Rol = 'Hemsire' | 'Hekim' | 'Sorumlu'
export const DEMO_SIFRE = 'Demo123!'

export interface Oturum { token: string; bitis: string; id: number; kullaniciAdi: string; adSoyad: string; rol: Rol }
export interface DozSatiri {
  id: number; orderId: number; hastaId: number; ilac: string; yuksekRiskli: boolean; doz: number; dozBirim: string; yol: string
  orderSurum: number; planlanan: string; durum: 'Bekliyor' | 'Uygulandi' | 'Iptal'; zamanDurumu: string; uygulayan: string | null; uygulamaZamani: string | null
}
export interface PanoHasta { id: number; adSoyad: string; yatak: string; protokolNo: string; alerjiler: string[]; yas: number }
export const alerjiListesi = (h: PanoHasta) => h.alerjiler
export interface SonUygulama {
  id: string; sonuc: 'Kabul' | 'Karantina' | 'Reddedildi'; neden: string | null; kanal: 'Anlik' | 'Kuyruk'; cihazId: string
  cihazZamani: string; sunucuZamani: string; hemsire: string; ilac: string; hastaId: number; planliDozId: number; orderSurum: number
  gerekce: string | null; nedenAciklama: string | null; ozetKisa: string
}
export interface Pano { sunucuZamani: string; hastalar: PanoHasta[]; dozlar: DozSatiri[]; acikInceleme: number; sonUygulamalar: SonUygulama[] }
export interface Zincir { saglam: boolean; kayit: number; kirikKayit: string | null }

export interface OrderSatiri {
  id: number; surum: number; doz: number; dozBirim: string; yol: string; siklikSaat: number; not: string | null; durum: 'Aktif' | 'Iptal'
  hekimAdi: string; guncellemeZamani: string
  hasta: { id: number; adSoyad: string; yatak: string; protokolNo: string }
  ilac: { id: number; ad: string; yuksekRiskli: boolean; uygunYollar: string }
}
export interface OrderSurumu { id: number; orderId: number; surum: number; doz: number; dozBirim: string; yol: string; durum: 'Aktif' | 'Iptal'; hekimAdi: string; neden: string | null; zaman: string }

export interface Kardes { id: string; planliDozId: number; sonuc: string; hemsire: string; cihazId: string; cihazSira: number; cihazZamani: string; sunucuZamani: string; kanal: string }
export interface Inceleme {
  id: number; tur: string; aciklama: string; durum: 'Acik' | 'Kapandi'; acilisZamani: string; karar: string | null; kapatanAdi: string | null; kapanisZamani: string | null
  uygulama: {
    id: string; orderSurum: number; gtin: string; seriNo: string | null; lotNo: string | null; skt: string | null; cihazId: string; cihazSira: number
    cihazZamani: string; sunucuZamani: string; gerekce: string | null; hemsire: string; ikinciHemsire: string | null; hasta: string; yatak: string
    ilac: string; planlananZaman: string; guncelSurum: number
  }
  ayniDoz: Kardes[]
}
export interface Etiketler {
  bileklikler: { adSoyad: string; yatak: string; protokolNo: string; dogumTarihi: string; kod: string }[]
  ilaclar: { ilac: string; gtin: string; lotNo: string; skt: string; seriNo: string; ham: string; insanOkunur: string; not: string }[]
}

export class ApiHatasi extends Error {
  durum: number
  kod?: string
  ek?: Record<string, unknown>
  constructor(durum: number, mesaj: string, kod?: string, ek?: Record<string, unknown>) {
    super(mesaj)
    this.durum = durum
    this.kod = kod
    this.ek = ek
  }
}

// ---------- Oturum ----------
const ANAHTAR = 'dozkalkan-panel-oturum'
export function oturumAl(): Oturum | null {
  const ham = sessionStorage.getItem(ANAHTAR)
  if (!ham) return null
  const o = JSON.parse(ham) as Oturum
  if (new Date(o.bitis) <= new Date()) { sessionStorage.removeItem(ANAHTAR); return null }
  return o
}
export async function girisYap(kullaniciAdi: string): Promise<Oturum> {
  const o = await api<Oturum>('/api/auth/giris', { method: 'POST', body: { kullaniciAdi, sifre: DEMO_SIFRE } })
  sessionStorage.setItem(ANAHTAR, JSON.stringify(o))
  return o
}
export const cikisYap = () => sessionStorage.removeItem(ANAHTAR)

export async function api<T>(yol: string, secenek: { method?: string; body?: unknown } = {}): Promise<T> {
  const o = oturumAl()
  const r = await fetch(yol, {
    method: secenek.method ?? 'GET',
    headers: { 'Content-Type': 'application/json', ...(o ? { Authorization: `Bearer ${o.token}` } : {}) },
    body: secenek.body === undefined ? undefined : JSON.stringify(secenek.body),
  })
  const metin = await r.text()
  const govde = metin ? JSON.parse(metin) : null
  if (!r.ok) throw new ApiHatasi(r.status, govde?.detail ?? govde?.title ?? `HTTP ${r.status}`, govde?.kod, govde?.ek)
  return govde as T
}

// ---------- Biçim ----------
const TZ = 'Europe/Istanbul'
export const saat = (iso: string) => new Date(iso).toLocaleTimeString('tr-TR', { timeZone: TZ, hour: '2-digit', minute: '2-digit' })
export const saatSn = (iso: string) => new Date(iso).toLocaleTimeString('tr-TR', { timeZone: TZ })
export const tarihSaat = (iso: string) => new Date(iso).toLocaleString('tr-TR', { timeZone: TZ, day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
export const sayi = (x: number) => String(Number(x.toFixed(2))).replace('.', ',')
export const yolAdi = (y: string) => ({ PO: 'Ağızdan (PO)', IV: 'Damar içi (IV)', IM: 'Kas içi (IM)', SC: 'Deri altı (SC)' } as Record<string, string>)[y] ?? y
/** Türkiye saatine göre gün içindeki dakika (UTC+3, yaz saati yok). */
export const trDakika = (iso: string | number) => { const d = new Date(new Date(iso).getTime() + 3 * 3600_000); return d.getUTCHours() * 60 + d.getUTCMinutes() }
export const trGunBasi = (ms: number) => { const g = ms + 3 * 3600_000; return g - (g % 86_400_000) - 3 * 3600_000 }

export const NEDEN_BASLIK: Record<string, string> = {
  MUKERRER: 'MÜKERRER DOZ', ESKI_ORDER: 'ORDER DEĞİŞTİ', ORDER_DEGISTI: 'ORDER DEĞİŞTİ', SUNUCU_ENGEL: 'SUNUCU ENGELİ', SAAT_SUPHELI: 'SAAT ŞÜPHELİ',
  ONAY_GECERSIZ: 'ONAY GEÇERSİZ', GEREKCE_GEREKLI: 'GEREKÇE EKSİK', ZATEN_UYGULANDI: 'ZATEN UYGULANDI', ALERJI: 'ALERJİ', YANLIS_HASTA: 'YANLIŞ HASTA',
  YANLIS_ILAC: 'YANLIŞ İLAÇ', SKT_GECTI: 'SKT GEÇTİ', GERI_CAGRILI: 'GERİ ÇAĞRILI', COK_ERKEN: 'ÇOK ERKEN', YANLIS_YOL: 'YANLIŞ YOL',
}
