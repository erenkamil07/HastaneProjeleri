import type { Gun, Karekod } from './karekod';

/**
 * Beş doğru denetçisi — sunucudaki Alan/BesDogru.cs'nin çevrimdışı ikizi. Saf fonksiyon: saat ve veri girdiden gelir.
 * Telefon bu sonuçla kilidi açar ya da kapatır; senkronda sunucu aynı kuralları kendi verisiyle yeniden çalıştırır
 * ve son sözü o söyler (bu yüzden buradaki "geçti" asla kesin kabul değildir).
 */
export type Adim = 'Hasta' | 'Ilac' | 'Doz' | 'Yol' | 'Zaman';
export type KontrolDurumu = 'Gecti' | 'Uyari' | 'Engel';
export interface Kontrol { adim: Adim; durum: KontrolDurumu; kod: string; mesaj: string }

export interface HastaBilgi { id: number; protokolNo: string; adSoyad: string; alerjiler: string[] }
export interface IlacBilgi {
  id: number; gtin: string; ad: string; etkenMadde: string; form: string; kuvvet: number; kuvvetBirim: string;
  uygunYollar: string[]; yuksekRiskli: boolean;
}
export interface OrderBilgi { id: number; hastaId: number; surum: number; doz: number; dozBirim: string; yol: string; iptal: boolean }

export interface DenetimGirdisi {
  bileklikHastasi: HastaBilgi;
  orderHastasi: HastaBilgi;
  order: OrderBilgi;
  orderIlaci: IlacBilgi;
  karekod: Karekod;
  planlanan: number; // epoch ms
  simdi: number;
  geriCagrili: boolean;
  dozZatenUygulandi: boolean;
}

export interface DenetimSonucu {
  kontroller: Kontrol[];
  ciftOnayGerekli: boolean;
  gerekceGerekli: boolean;
  adet: number | null;
  engelli: boolean;
  ilkEngel: Kontrol | null;
}

export const PENCERE_DK = 30;
export const EN_ERKEN_DK = 60;
export const KACIRILDI_DK = 120;
const TR_MS = 3 * 3600_000;
export const ADIMLAR: Adim[] = ['Hasta', 'Ilac', 'Doz', 'Yol', 'Zaman'];

const esit = (a: string, b: string) => a.trim().toLocaleLowerCase('tr') === b.trim().toLocaleLowerCase('tr');

/** C# "0.##" gibi: en çok n ondalık, Türkçe virgül. */
export const sayi = (x: number, n = 2) => String(Number(x.toFixed(n))).replace('.', ',');
const iki = (n: number) => String(n).padStart(2, '0');
export const gunMetni = (g: Gun) => `${g.slice(8, 10)}.${g.slice(5, 7)}.${g.slice(0, 4)}`;
export function trGun(ms: number): Gun {
  const d = new Date(ms + TR_MS);
  return `${d.getUTCFullYear()}-${iki(d.getUTCMonth() + 1)}-${iki(d.getUTCDate())}`;
}
export function trSaat(ms: number): string {
  const d = new Date(ms + TR_MS);
  return `${iki(d.getUTCHours())}:${iki(d.getUTCMinutes())}`;
}

export const formAdi = (f: string) =>
  ({ Tablet: 'tablet', Kapsul: 'kapsül', Ampul: 'ampul', Flakon: 'flakon', Kalem: 'kalem', Enjektor: 'enjektör', Serum: 'serum' })[f] ?? f;

export const yolAdi = (y: string) =>
  ({ PO: 'Ağızdan (PO)', IV: 'Damar içi (IV)', IM: 'Kas içi (IM)', SC: 'Deri altı (SC)' })[y.toUpperCase()] ?? y;

const k = (adim: Adim, durum: KontrolDurumu, kod: string, mesaj: string): Kontrol => ({ adim, durum, kod, mesaj });

function hastaAdimi(g: DenetimGirdisi): Kontrol {
  if (g.bileklikHastasi.id !== g.orderHastasi.id)
    return k('Hasta', 'Engel', 'YANLIS_HASTA',
      `Bileklik ${g.bileklikHastasi.adSoyad} (${g.bileklikHastasi.protokolNo}); order ${g.orderHastasi.adSoyad} için.`);
  const alerji = g.orderHastasi.alerjiler.find((a) => esit(a, g.orderIlaci.etkenMadde));
  if (alerji) return k('Hasta', 'Engel', 'ALERJI', `Hastanın kayıtlı ${alerji.trim()} alerjisi var.`);
  return k('Hasta', 'Gecti', 'DOGRU_HASTA', `${g.orderHastasi.adSoyad} · ${g.orderHastasi.protokolNo}`);
}

function ilacAdimi(g: DenetimGirdisi): Kontrol {
  if (g.order.iptal) return k('Ilac', 'Engel', 'ORDER_IPTAL', "Hekim bu order'ı iptal etti.");
  if (g.karekod.gtin !== g.orderIlaci.gtin)
    return k('Ilac', 'Engel', 'YANLIS_ILAC', `Okutulan GTIN ${g.karekod.gtin}; order ${g.orderIlaci.ad} (${g.orderIlaci.gtin}).`);
  if (g.geriCagrili) return k('Ilac', 'Engel', 'GERI_CAGRILI', `Parti ${g.karekod.lotNo} geri çağrıldı.`);
  const skt = g.karekod.skt;
  if (!skt) return k('Ilac', 'Uyari', 'SKT_YOK', 'Karekodda son kullanma tarihi yok; kutuyu elle kontrol edin.');
  if (skt < trGun(g.simdi)) return k('Ilac', 'Engel', 'SKT_GECTI', `Son kullanma tarihi ${gunMetni(skt)} geçmiş.`);
  return k('Ilac', 'Gecti', 'DOGRU_ILAC', `${g.orderIlaci.ad} · SKT ${gunMetni(skt)}`);
}

function dozAdimi(g: DenetimGirdisi): [Kontrol, number | null] {
  const i = g.orderIlaci;
  const dozMetni = `${sayi(g.order.doz)} ${g.order.dozBirim}`;
  if (!esit(g.order.dozBirim, i.kuvvetBirim) || i.kuvvet <= 0)
    return [k('Doz', 'Uyari', 'BIRIM_UYUSMAZ', `Order ${dozMetni}, ilaç ${sayi(i.kuvvet)} ${i.kuvvetBirim}: birimleri elle doğrulayın.`), null];
  const adet = Math.round((g.order.doz / i.kuvvet) * 1000) / 1000;
  const tekDozluk = ['Tablet', 'Kapsul', 'Ampul', 'Enjektor'].includes(i.form);
  if (tekDozluk && adet !== Math.floor(adet))
    return [k('Doz', 'Uyari', 'BOLUNMUS_DOZ', `${dozMetni} = ${sayi(adet, 3)} ${formAdi(i.form)}: bölünmüş doz.`), adet];
  if (i.yuksekRiskli)
    return [k('Doz', 'Uyari', 'YUKSEK_RISK', `${dozMetni} · yüksek riskli ilaç, ikinci hemşire onayı gerekli.`), adet];
  return [k('Doz', 'Gecti', 'DOGRU_DOZ', dozMetni + (tekDozluk ? ` = ${sayi(adet, 3)} ${formAdi(i.form)}` : '')), adet];
}

const yolAdimi = (g: DenetimGirdisi): Kontrol =>
  g.orderIlaci.uygunYollar.some((y) => esit(y, g.order.yol))
    ? k('Yol', 'Gecti', 'DOGRU_YOL', yolAdi(g.order.yol))
    : k('Yol', 'Engel', 'YANLIS_YOL', `${g.orderIlaci.ad} ${yolAdi(g.order.yol)} uygulanamaz.`);

function zamanAdimi(g: DenetimGirdisi): Kontrol {
  if (g.dozZatenUygulandi) return k('Zaman', 'Engel', 'ZATEN_UYGULANDI', 'Bu doz daha önce uygulandı olarak kayıtlı.');
  const farkDk = (g.simdi - g.planlanan) / 60_000;
  const dk = Math.round(Math.abs(farkDk));
  const saat = trSaat(g.planlanan);
  if (Math.abs(farkDk) <= PENCERE_DK) return k('Zaman', 'Gecti', 'ZAMANINDA', `Planlanan ${saat} · pencere ±${PENCERE_DK} dk`);
  if (farkDk < 0)
    return farkDk < -EN_ERKEN_DK
      ? k('Zaman', 'Engel', 'COK_ERKEN', `Planlanan ${saat}; ${dk} dk erken. En fazla ${EN_ERKEN_DK} dk önce uygulanabilir.`)
      : k('Zaman', 'Uyari', 'ERKEN', `Planlanan ${saat}; ${dk} dk erken. Gerekçe gerekli.`);
  return farkDk > KACIRILDI_DK
    ? k('Zaman', 'Uyari', 'KACIRILDI', `Planlanan ${saat}; ${dk} dk geçti. Kaçırılmış doz, gerekçe gerekli.`)
    : k('Zaman', 'Uyari', 'GEC', `Planlanan ${saat}; ${dk} dk geç. Gerekçe gerekli.`);
}

export function denetle(g: DenetimGirdisi): DenetimSonucu {
  const [doz, adet] = dozAdimi(g);
  const kontroller = [hastaAdimi(g), ilacAdimi(g), doz, yolAdimi(g), zamanAdimi(g)];
  const ilkEngel = kontroller.find((x) => x.durum === 'Engel') ?? null;
  return {
    kontroller,
    ciftOnayGerekli: g.orderIlaci.yuksekRiskli,
    gerekceGerekli: kontroller.some((x) => x.adim === 'Zaman' && x.durum === 'Uyari'),
    adet,
    engelli: ilkEngel !== null,
    ilkEngel,
  };
}

/** Engel ekranındaki tek kelimelik başlık. */
export const ENGEL_BASLIK: Record<string, string> = {
  YANLIS_HASTA: 'YANLIŞ HASTA', ALERJI: 'ALERJİ', ORDER_IPTAL: 'ORDER İPTAL', YANLIS_ILAC: 'YANLIŞ İLAÇ',
  GERI_CAGRILI: 'GERİ ÇAĞRILI', SKT_GECTI: 'SKT GEÇTİ', YANLIS_YOL: 'YANLIŞ YOL', ZATEN_UYGULANDI: 'ZATEN UYGULANDI',
  COK_ERKEN: 'ÇOK ERKEN', ORDER_DEGISTI: 'ORDER DEĞİŞTİ', ESKI_ORDER: 'ORDER DEĞİŞTİ', MUKERRER: 'MÜKERRER DOZ',
  ONAY_GECERSIZ: 'ONAY GEÇERSİZ', SAAT_SUPHELI: 'SAAT ŞÜPHELİ', SUNUCU_ENGEL: 'SUNUCU ENGELİ',
};
