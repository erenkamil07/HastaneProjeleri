// API istemcisi ve tipler. Sunucu enum'ları metin olarak döner (JsonStringEnumConverter).

export type Cinsiyet = 'Erkek' | 'Kadin'
export type SosyalGuvence = 'SGK' | 'Ucretli' | 'OzelSigorta'
export type BasvuruDurumu = 'Acik' | 'MuayeneTamamlandi' | 'Faturalandi' | 'Iptal'
export type ProvizyonDurumu = 'Gerekmiyor' | 'Bekliyor' | 'Alindi' | 'Basarisiz'
export type IslemKategorisi = 'Muayene' | 'Laboratuvar' | 'Goruntuleme' | 'Girisimsel'
export type KuralSeviyesi = 'Uyari' | 'Engelleyici'
export type TaniTipi = 'On' | 'Kesin'
export type PaketDurumu = 'Bekliyor' | 'Gonderildi' | 'TekrarDenenecek' | 'Basarisiz'

export interface Hasta {
  id: number
  tckn: string
  ad: string
  soyad: string
  dogumTarihi: string
  cinsiyet: Cinsiyet
  guvence: SosyalGuvence
  telefon?: string
}

export interface Brans { kod: string; ad: string }
export interface Hekim { id: number; adSoyad: string; bransKodu: string }
export interface Icd10 { kod: string; ad: string }
export interface SutIslem {
  kod: string; ad: string; kategori: IslemKategorisi; fiyat: number; endikasyonZorunlu: boolean
  minBasamak: number; cinsiyetKisiti?: Cinsiyet | null; loincKodlari: string[]
}
export interface LoincTest { kod: string; ad: string; birim: string; refAlt?: number; refUst?: number; panikAlt?: number; panikUst?: number }

export interface BasvuruListe {
  id: number; protokolNo: string; basvuruZamani: string; durum: BasvuruDurumu
  hastaId: number; hastaAdSoyad: string; tckn: string; guvence: SosyalGuvence
  bransKodu: string; bransAdi: string; hekimAdi: string
  provizyonDurumu: ProvizyonDurumu; provizyonTakipNo?: string
}

export interface LabSonuc {
  id: number; loincKodu: string; testAdi: string; deger: number; birim: string
  refAlt?: number; refUst?: number; referansDisi: boolean; panik: boolean
}

export interface Istem {
  id: number; sutKodu: string; ad: string; kategori: IslemKategorisi; adet: number; fiyat: number
  endikasyon?: string; endikasyonZorunlu: boolean; istemZamani: string; sonucRaporu?: string
  beklenenLoincKodlari: string[]; sonuclar: LabSonuc[]
}

export interface Muayene { sikayet?: string; hikaye?: string; bulgu?: string; plan?: string }

export interface BasvuruDetay {
  id: number; protokolNo: string; basvuruZamani: string; durum: BasvuruDurumu
  hasta: Hasta; bransKodu: string; bransAdi: string; hekimId: number; hekimAdi: string
  provizyonDurumu: ProvizyonDurumu; provizyonTakipNo?: string; provizyonMesaji?: string
  muayene?: Muayene; tanilar: { id: number; icd10Kodu: string; ad: string; tip: TaniTipi }[]
  istemler: Istem[]; faturaZamani?: string
}

export interface Bulgu {
  kuralKodu: string; kuralAdi: string; seviye: KuralSeviyesi; mesaj: string; oneri: string
  istemId?: number; riskliTutar: number
}

export interface DenetimSonucu {
  faturalanabilirMi: boolean; riskSkoru: number; toplamTutar: number; riskliTutar: number; bulgular: Bulgu[]
}

export class ApiHatasi extends Error {
  durum: number
  veri: unknown
  constructor(durum: number, mesaj: string, veri: unknown) {
    super(mesaj)
    this.durum = durum
    this.veri = veri
  }
}

function hataMesaji(veri: unknown, durum: number): string {
  if (veri && typeof veri === 'object') {
    const v = veri as { errors?: Record<string, string[]>; title?: string; detail?: string }
    if (v.errors) return Object.values(v.errors).flat().join(' ')
    if (v.detail) return v.detail
    if (v.title) return v.title
  }
  return `İstek başarısız (HTTP ${durum})`
}

// ---------- Oturum ----------

export type Rol = 'Sekreter' | 'Hekim' | 'Faturaci' | 'Yonetici'
export interface Oturum {
  token: string; bitis: string; kullaniciAdi: string; adSoyad: string; rol: Rol; hekimId?: number | null
}

// sessionStorage: sekme kapanınca oturum biter (paylaşılan hastane bilgisayarlarında daha güvenli).
const OTURUM_ANAHTARI = 'oturum'
const OTURUM_OLAYI = 'oturum-degisti'

export function oturumAl(): Oturum | null {
  const ham = sessionStorage.getItem(OTURUM_ANAHTARI)
  if (!ham) return null
  const o = JSON.parse(ham) as Oturum
  if (new Date(o.bitis) <= new Date()) {
    sessionStorage.removeItem(OTURUM_ANAHTARI)
    return null
  }
  return o
}

function oturumAyarla(o: Oturum | null) {
  if (o) sessionStorage.setItem(OTURUM_ANAHTARI, JSON.stringify(o))
  else sessionStorage.removeItem(OTURUM_ANAHTARI)
  window.dispatchEvent(new Event(OTURUM_OLAYI))
}

export async function girisYap(kullaniciAdi: string, sifre: string) {
  oturumAyarla(await api<Oturum>('/api/auth/giris', { method: 'POST', body: { kullaniciAdi, sifre } }))
}

export const cikisYap = () => oturumAyarla(null)

export function oturumDinle(fn: () => void) {
  window.addEventListener(OTURUM_OLAYI, fn)
  return () => window.removeEventListener(OTURUM_OLAYI, fn)
}

export async function api<T>(yol: string, secenek: { method?: string; body?: unknown } = {}): Promise<T> {
  const oturum = oturumAl()
  const yanit = await fetch(yol, {
    method: secenek.method ?? 'GET',
    headers: {
      'Content-Type': 'application/json',
      ...(oturum ? { Authorization: `Bearer ${oturum.token}` } : {}),
    },
    body: secenek.body === undefined ? undefined : JSON.stringify(secenek.body),
  })
  const metin = await yanit.text()
  const veri = metin ? JSON.parse(metin) : undefined
  // Token süresi dolmuş/geçersiz: oturumu kapat, giriş ekranına dön.
  if (yanit.status === 401 && oturum) cikisYap()
  if (!yanit.ok) throw new ApiHatasi(yanit.status, hataMesaji(veri, yanit.status), veri)
  return veri as T
}

// ---------- Biçimlendirme yardımcıları ----------

const tl = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 2 })
export const paraBicimi = (n: number) => tl.format(n)
export const tarihSaat = (s: string) =>
  new Date(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' })
export const saat = (s: string) => new Date(s).toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' })
export const bugunIso = () => {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}

export const durumMetni: Record<BasvuruDurumu, string> = {
  Acik: 'Bekliyor', MuayeneTamamlandi: 'Muayene bitti', Faturalandi: 'Faturalandı', Iptal: 'İptal',
}
export const guvenceMetni: Record<SosyalGuvence, string> = { SGK: 'SGK', Ucretli: 'Ücretli', OzelSigorta: 'Özel sigorta' }
export const provizyonMetni: Record<ProvizyonDurumu, string> = {
  Gerekmiyor: 'Gerekmiyor', Bekliyor: 'Bekliyor', Alindi: 'Alındı', Basarisiz: 'Alınamadı',
}
export const paketDurumMetni: Record<PaketDurumu, string> = {
  Bekliyor: 'Bekliyor', Gonderildi: 'Gönderildi', TekrarDenenecek: 'Tekrar denenecek', Basarisiz: 'Başarısız',
}
export const paketAdi: Record<string, string> = { '103': 'Muayene', '105': 'Lab sonuç', '106': 'Çıkış' }

/** T.C. kimlik numarası algoritma kontrolü (sunucudaki ile aynı). */
export function tcknGecerliMi(t: string): boolean {
  if (!/^[1-9]\d{10}$/.test(t)) return false
  const d = [...t].map(Number)
  const tek = d[0] + d[2] + d[4] + d[6] + d[8]
  const cift = d[1] + d[3] + d[5] + d[7]
  if (d[9] !== (((tek * 7 - cift) % 10) + 10) % 10) return false
  return d[10] === d.slice(0, 10).reduce((a, b) => a + b, 0) % 10
}
