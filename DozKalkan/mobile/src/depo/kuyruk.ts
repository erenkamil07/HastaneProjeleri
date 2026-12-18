import * as SQLite from 'expo-sqlite';
import type { OlaySonucu, Sonuc, UygulamaOlayi } from '../api';
import { cihazId } from './kimlik';

export { cihazId, sonrakiSira, uuidv7 } from './kimlik';

/**
 * Cihazın olay günlüğü (expo-sqlite). Her başucu uygulaması önce buraya yazılır:
 *  - çevrimiçi: anında /api/uygulamalar'a gider, sonuç satıra işlenir;
 *  - çevrimdışı: 'Kuyrukta' kalır, bağlantı gelince /api/senkron ile toplu gönderilir.
 * Olay kimliği UUIDv7 (zaman sıralı) ve cihaz sıra numarası sunucuda idempotensi sağlar: aynı olay iki kez
 * gönderilse de tek kayıt açılır.
 */
export type YerelDurum = 'Kuyrukta' | Sonuc;
// Web önizleme sürümü: kuyruk.web.ts (aynı arayüz, sessionStorage).

export interface KuyrukSatiri {
  id: string; dozId: number; hastaId: number; hasta: string; ilac: string; olay: UygulamaOlayi;
  durum: YerelDurum; neden: string | null; aciklama: string | null; sunucuZamani: string | null; ozet: string | null; kanal: 'Anlik' | 'Kuyruk';
}

let dbSozu: Promise<SQLite.SQLiteDatabase> | null = null;
function db() {
  dbSozu ??= (async () => {
    const d = await SQLite.openDatabaseAsync(`dozkalkan-${cihazId()}.db`);
    await d.execAsync(`
      CREATE TABLE IF NOT EXISTS olaylar (
        id TEXT PRIMARY KEY NOT NULL,
        doz_id INTEGER NOT NULL,
        hasta_id INTEGER NOT NULL,
        hasta TEXT NOT NULL,
        ilac TEXT NOT NULL,
        olay TEXT NOT NULL,
        durum TEXT NOT NULL,
        neden TEXT, aciklama TEXT, sunucu_zamani TEXT, ozet TEXT,
        kanal TEXT NOT NULL,
        sira INTEGER NOT NULL
      );
      CREATE INDEX IF NOT EXISTS ix_olaylar_durum ON olaylar(durum);`);
    return d;
  })();
  return dbSozu;
}

interface Ham {
  id: string; doz_id: number; hasta_id: number; hasta: string; ilac: string; olay: string; durum: YerelDurum;
  neden: string | null; aciklama: string | null; sunucu_zamani: string | null; ozet: string | null; kanal: 'Anlik' | 'Kuyruk';
}
const cevir = (h: Ham): KuyrukSatiri => ({
  id: h.id, dozId: h.doz_id, hastaId: h.hasta_id, hasta: h.hasta, ilac: h.ilac, olay: JSON.parse(h.olay), durum: h.durum,
  neden: h.neden, aciklama: h.aciklama, sunucuZamani: h.sunucu_zamani, ozet: h.ozet, kanal: h.kanal,
});

export const kuyruk = {
  async ekle(s: Omit<KuyrukSatiri, 'durum' | 'neden' | 'aciklama' | 'sunucuZamani' | 'ozet'>) {
    await (await db()).runAsync(
      'INSERT OR IGNORE INTO olaylar (id, doz_id, hasta_id, hasta, ilac, olay, durum, kanal, sira) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)',
      s.id, s.dozId, s.hastaId, s.hasta, s.ilac, JSON.stringify(s.olay), 'Kuyrukta', s.kanal, s.olay.cihazSira);
  },
  async sonucYaz(r: OlaySonucu) {
    await (await db()).runAsync(
      'UPDATE olaylar SET durum = ?, neden = ?, aciklama = ?, sunucu_zamani = ?, ozet = ? WHERE id = ?',
      r.sonuc, r.neden, r.aciklama, r.sunucuZamani, r.ozet, r.id);
  },
  /** Anlık gönderim ağ hatasıyla düştüyse olay kaybolmaz: kuyruğa devredilir. */
  async kuyrugaDevret(id: string) {
    await (await db()).runAsync("UPDATE olaylar SET kanal = 'Kuyruk' WHERE id = ?", id);
  },
  async bekleyenler(): Promise<KuyrukSatiri[]> {
    return (await (await db()).getAllAsync<Ham>("SELECT * FROM olaylar WHERE durum = 'Kuyrukta' ORDER BY sira")).map(cevir);
  },
  async hepsi(): Promise<KuyrukSatiri[]> {
    return (await (await db()).getAllAsync<Ham>('SELECT * FROM olaylar ORDER BY sira DESC LIMIT 100')).map(cevir);
  },
  /** Bu cihazda yerelde uygulanmış (kuyrukta ya da kabul) dozlar: aynı telefon aynı dozu iki kez okutamasın. */
  async yereldeUygulananlar(): Promise<Set<number>> {
    const r = await (await db()).getAllAsync<{ doz_id: number }>("SELECT doz_id FROM olaylar WHERE durum IN ('Kuyrukta', 'Kabul')");
    return new Set(r.map((x) => x.doz_id));
  },
  async temizle() {
    await (await db()).execAsync('DELETE FROM olaylar');
  },
};
