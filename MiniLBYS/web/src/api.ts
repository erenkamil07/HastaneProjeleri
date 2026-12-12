// LBYS API istemcisi, oturum ve tipler. Enum'lar sunucudan metin olarak gelir.

export type Rol = 'Kabul' | 'Teknisyen' | 'Uzman'
export type NumuneTipi = 'Serum' | 'TamKan'
export type Oncelik = 'Rutin' | 'Acil'
export type NumuneDurumu = 'Kabul' | 'Cihazda' | 'Sonuclandi' | 'Onaylandi' | 'Red'
export type TetkikDurumu = 'Istendi' | 'CihazaGonderildi' | 'SonucGeldi' | 'TeknikOnayli' | 'Onaylandi' | 'TekrarIstendi'
export type Senaryo = 'Rastgele' | 'Normal' | 'Panik' | 'Hemoliz' | 'Yetersiz'

export interface Test {
  loincKodu: string; ad: string; kisaAd: string; bolum: string; numuneTipi: NumuneTipi; birim: string
  refAlt?: number; refUst?: number; panikAlt?: number; panikUst?: number; deltaEsikYuzde?: number; otomatikOnay: boolean
}
export interface Hasta { id: number; tckn: string; ad: string; soyad: string; dogumTarihi: string; cinsiyet: 'Erkek' | 'Kadin' }

export interface NumuneListe {
  id: number; barkod: string; numuneTipi: NumuneTipi; oncelik: Oncelik; durum: NumuneDurumu; kabulZamani: string
  isteyenBirim: string; hasta: string; tetkikSayisi: number; sonucSayisi: number; teknikOnayBekleyen: number
  panik: boolean; bildirilmemisPanik: boolean
}

export interface Sonuc {
  id: number; hamDeger: string; deger?: number; bayrak: string; panik: boolean; cihazKodu: string; cihazBayragi: string
  cihazNotu?: string; olcumZamani: string; alinmaZamani: string; oncekiDeger?: number; deltaYuzde?: number; deltaAsildi: boolean
  otomatikOnaylandi: boolean; onayEngelleri: string[]; teknikOnaylayan?: string; teknikOnayZamani?: string
  uzmanOnaylayan?: string; uzmanOnayZamani?: string
  panikBildirim?: { bildirilenKisi: string; bildirimYolu: string; bildirimZamani: string; bildiren: string; not?: string }
}

export interface NumuneDetay {
  id: number; barkod: string; numuneTipi: NumuneTipi; oncelik: Oncelik; durum: NumuneDurumu; kabulZamani: string; kabulEden: string
  isteyenBirim: string; redNedeni?: string; onayZamani?: string
  hasta: { id: number; tckn: string; adSoyad: string; cinsiyet: string; dogumTarihi: string }
  tetkikler: {
    id: number; loincKodu: string; ad: string; kisaAd: string; birim: string; refAlt?: number; refUst?: number; durum: TetkikDurumu
    sonuc?: Sonuc; onceki: { id: number; hamDeger: string; deger?: number; alinmaZamani: string; bayrak: string }[]
  }[]
}

export class ApiHatasi extends Error {
  durum: number
  constructor(durum: number, mesaj: string) {
    super(mesaj)
    this.durum = durum
  }
}

function hataMesaji(veri: unknown, durum: number): string {
  if (veri && typeof veri === 'object') {
    const v = veri as { errors?: Record<string, string[]>; title?: string; detail?: string; hata?: string }
    if (v.errors) return Object.values(v.errors).flat().join(' ')
    if (v.detail) return v.detail
    if (v.hata) return v.hata
    if (v.title) return v.title
  }
  return `İstek başarısız (HTTP ${durum})`
}

// ---------- Oturum ----------

export interface Oturum { token: string; bitis: string; kullaniciAdi: string; adSoyad: string; rol: Rol }
const ANAHTAR = 'lbys-oturum'
const OLAY = 'lbys-oturum-degisti'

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
  if (yanit.status === 401 && oturum && yol.startsWith('/api')) cikisYap()
  if (!yanit.ok) throw new ApiHatasi(yanit.status, hataMesaji(veri, yanit.status))
  return veri as T
}

/** Sanal cihaza numune yükler (simülatör; gerçekte tüpü cihaza koyan laborant). */
export const cihazaYukle = (cihaz: string, barkod: string, senaryo: Senaryo) =>
  api(`/sim/cihazlar/${cihaz}/numune`, { method: 'POST', body: { barkod, senaryo } })

// ---------- Biçim ----------
export const saat = (s: string) => new Date(s).toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' })
export const saatSn = (s: string) => new Date(s).toLocaleTimeString('tr-TR')
export const tarihSaat = (s: string) =>
  new Date(s).toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })
export const sayi = (n?: number | null, ondalik?: number) =>
  n == null ? '—' : n.toLocaleString('tr-TR', ondalik == null ? undefined : { minimumFractionDigits: ondalik, maximumFractionDigits: ondalik })
export const bugunIso = () => {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}
export const aralik = (alt?: number, ust?: number) =>
  alt == null && ust == null ? '—' : alt == null ? `< ${sayi(ust)}` : ust == null ? `> ${sayi(alt)}` : `${sayi(alt)} – ${sayi(ust)}`

export const numuneDurumMetni: Record<NumuneDurumu, string> = {
  Kabul: 'Kabul edildi', Cihazda: 'Cihazda', Sonuclandi: 'Sonuçlandı', Onaylandi: 'Onaylandı', Red: 'Reddedildi',
}
export const tetkikDurumMetni: Record<TetkikDurumu, string> = {
  Istendi: 'İstendi', CihazaGonderildi: 'Cihazda', SonucGeldi: 'Teknik onay bekliyor', TeknikOnayli: 'Uzman onayı bekliyor',
  Onaylandi: 'Onaylandı', TekrarIstendi: 'Tekrar istendi',
}
export const tupAdi: Record<NumuneTipi, string> = { Serum: 'Serum (sarı kapak)', TamKan: 'EDTA tam kan (mor kapak)' }
export const cihazKodu: Record<NumuneTipi, string> = { Serum: 'BIOKIM-1', TamKan: 'HEMATO-1' }
