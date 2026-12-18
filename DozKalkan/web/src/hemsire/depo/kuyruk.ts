import { PROFIL } from '../../profil'
import type { OlaySonucu, Sonuc, UygulamaOlayi } from '../api'

export type YerelDurum = 'Kuyrukta' | Sonuc
export interface KuyrukSatiri {
  id: string; dozId: number; hastaId: number; hasta: string; ilac: string; olay: UygulamaOlayi; kanal: 'Anlik' | 'Kuyruk'
  durum: YerelDurum; neden: string | null; aciklama: string | null; sunucuZamani: string | null; ozet: string | null
}

/**
 * Çevrimdışı olay kuyruğu: IndexedDB. Her olay önce buraya yazılır, sonra gönderilir; sekme kapansa, telefon
 * yeniden başlasa da bekleyen kayıt kaybolmaz. Profil başına ayrı veritabanı.
 */
const DEPO = 'olaylar'
let db: Promise<IDBDatabase> | null = null
const ac = () => (db ??= new Promise((coz, red) => {
  const r = indexedDB.open(`dozkalkan-${PROFIL}`, 1)
  r.onupgradeneeded = () => r.result.createObjectStore(DEPO, { keyPath: 'id' })
  r.onsuccess = () => coz(r.result)
  r.onerror = () => red(r.error)
}))

async function islem<T>(mod: IDBTransactionMode, f: (s: IDBObjectStore) => IDBRequest<T> | void): Promise<T | undefined> {
  const d = await ac()
  return new Promise((coz, red) => {
    const t = d.transaction(DEPO, mod)
    const r = f(t.objectStore(DEPO))
    t.oncomplete = () => coz(r ? r.result : undefined)
    t.onerror = () => red(t.error)
  })
}
const hepsiniOku = async () => ((await islem('readonly', (s) => s.getAll() as IDBRequest<KuyrukSatiri[]>)) ?? [])
const guncelle = async (id: string, f: (x: KuyrukSatiri) => KuyrukSatiri) => {
  await islem('readwrite', (s) => {
    const r = s.get(id)
    r.onsuccess = () => { if (r.result) s.put(f(r.result as KuyrukSatiri)) }
  })
}
const sirala = (l: KuyrukSatiri[]) => l.sort((a, b) => a.olay.cihazSira - b.olay.cihazSira)

export const kuyruk = {
  async ekle(s: Omit<KuyrukSatiri, 'durum' | 'neden' | 'aciklama' | 'sunucuZamani' | 'ozet'>) {
    await islem('readwrite', (st) => { st.add({ ...s, durum: 'Kuyrukta', neden: null, aciklama: null, sunucuZamani: null, ozet: null }) })
  },
  sonucYaz: (r: OlaySonucu) => guncelle(r.id, (x) => ({ ...x, durum: r.sonuc, neden: r.neden, aciklama: r.aciklama, sunucuZamani: r.sunucuZamani, ozet: r.ozet })),
  kuyrugaDevret: (id: string) => guncelle(id, (x) => ({ ...x, kanal: 'Kuyruk' })),
  async bekleyenler() { return sirala((await hepsiniOku()).filter((x) => x.durum === 'Kuyrukta')) },
  async hepsi() { return sirala(await hepsiniOku()).reverse().slice(0, 100) },
  async yereldeUygulananlar() { return new Set((await hepsiniOku()).filter((x) => x.durum === 'Kuyrukta' || x.durum === 'Kabul').map((x) => x.dozId)) },
}
