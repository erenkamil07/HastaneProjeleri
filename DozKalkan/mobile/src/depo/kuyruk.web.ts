import type { OlaySonucu, Sonuc } from '../api';
import { cihazId } from './kimlik';
import type { KuyrukSatiri } from './kuyruk';

export { cihazId, sonrakiSira, uuidv7 } from './kimlik';
export type { KuyrukSatiri } from './kuyruk';
export type YerelDurum = 'Kuyrukta' | Sonuc;

/**
 * Web önizleme kuyruğu. expo-sqlite'ın web sürümü OPFS dosya havuzunu sekme başına kilitlediği için videodaki
 * "iki sekme = iki telefon" senaryosunda SQLite kullanılamıyor; aynı arayüz sekmeye özel sessionStorage ile.
 * Telefonda kuyruk.ts (expo-sqlite) çalışır.
 */
const anahtar = () => `dk:olaylar:${cihazId()}`;
const oku = (): KuyrukSatiri[] => JSON.parse(sessionStorage.getItem(anahtar()) ?? '[]');
const yaz = (l: KuyrukSatiri[]) => sessionStorage.setItem(anahtar(), JSON.stringify(l));
const sirala = (l: KuyrukSatiri[]) => l.sort((a, b) => a.olay.cihazSira - b.olay.cihazSira);

export const kuyruk = {
  async ekle(s: Omit<KuyrukSatiri, 'durum' | 'neden' | 'aciklama' | 'sunucuZamani' | 'ozet'>) {
    const l = oku();
    if (!l.some((x) => x.id === s.id)) l.push({ ...s, durum: 'Kuyrukta', neden: null, aciklama: null, sunucuZamani: null, ozet: null });
    yaz(l);
  },
  async sonucYaz(r: OlaySonucu) {
    yaz(oku().map((x) => (x.id === r.id ? { ...x, durum: r.sonuc, neden: r.neden, aciklama: r.aciklama, sunucuZamani: r.sunucuZamani, ozet: r.ozet } : x)));
  },
  async kuyrugaDevret(id: string) {
    yaz(oku().map((x) => (x.id === id ? { ...x, kanal: 'Kuyruk' as const } : x)));
  },
  async bekleyenler() { return sirala(oku().filter((x) => x.durum === 'Kuyrukta')); },
  async hepsi() { return sirala(oku()).reverse().slice(0, 100); },
  async yereldeUygulananlar() { return new Set(oku().filter((x) => x.durum === 'Kuyrukta' || x.durum === 'Kabul').map((x) => x.dozId)); },
  async temizle() { yaz([]); },
};
