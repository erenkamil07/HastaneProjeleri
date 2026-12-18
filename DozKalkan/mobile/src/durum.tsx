import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { api, ApiHatasi, tokenAyarla, type Etiketler, type OlaySonucu, type Oturum, type Paket, type UygulamaOlayi } from './api';
import { kv } from './depo/kv';
import { cihazId, kuyruk, sonrakiSira, uuidv7, type KuyrukSatiri } from './depo/kuyruk';

/**
 * Uygulama durumu: oturum, çevrimdışı paket, bağlantı ve kuyruk. Bağlantı 4 sn'de bir /api/saglik ile yoklanır
 * (SignalR yok, bilinçli olarak polling). "Uçak modu" demo anahtarı gerçek ağı kapatmadan çevrimdışı davranır.
 */
export const DEMO_SIFRE = 'Demo123!';

export interface KayitSonucu { olay: UygulamaOlayi; kanal: 'Anlik' | 'Kuyruk'; sonuc: OlaySonucu | null }
export interface YeniOlay {
  dozId: number; orderSurum: number; bileklikKodu: string; karekod: string; onayQr: string | null; gerekce: string | null;
  hastaId: number; hasta: string; ilac: string; okumaAni: number;
}

interface Durum {
  oturum: Oturum | null;
  paket: Paket | null;
  etiketler: Etiketler | null;
  cevrimici: boolean;
  ucakModu: boolean;
  senkronda: boolean;
  bekleyen: number;
  karantina: number;
  sonSenkron: string | null;
  yerelUygulanan: Set<number>;
  saatFarkiMs: number;
  cihaz: string;
  surum: number; // kuyruk değişince artar; listeler yeniden okur
  giris(kullaniciAdi: string): Promise<void>;
  cikis(): Promise<void>;
  paketYenile(): Promise<void>;
  senkronla(): Promise<OlaySonucu[]>;
  kaydet(o: YeniOlay): Promise<KayitSonucu>;
  ucakModuAyarla(acik: boolean): void;
}

const Baglam = createContext<Durum | null>(null);
export const useDurum = () => {
  const d = useContext(Baglam);
  if (!d) throw new Error('DurumSaglayici eksik');
  return d;
};

const agHatasiMi = (e: unknown) => !(e instanceof ApiHatasi);

export function DurumSaglayici({ children }: { children: ReactNode }) {
  const [oturum, setOturum] = useState<Oturum | null>(() => kv.json<Oturum>('oturum'));
  const [paket, setPaket] = useState<Paket | null>(() => kv.json<Paket>('paket'));
  const [etiketler, setEtiketler] = useState<Etiketler | null>(() => kv.json<Etiketler>('etiketler'));
  const [cevrimici, setCevrimici] = useState(false);
  const [ucakModu, setUcakModu] = useState(() => kv.al('ucak') === '1');
  const [senkronda, setSenkronda] = useState(false);
  const [satirlar, setSatirlar] = useState<KuyrukSatiri[]>([]);
  const [yerelUygulanan, setYerel] = useState<Set<number>>(new Set());
  const [sonSenkron, setSonSenkron] = useState<string | null>(() => kv.al('sonSenkron'));
  const [saatFarkiMs, setSaatFarki] = useState(0);
  const [surum, setSurum] = useState(0);
  const cihaz = useMemo(cihazId, []);
  const senkronKilidi = useRef(false);

  if (oturum) tokenAyarla(oturum.token);

  const kuyruguOku = useCallback(async () => {
    setSatirlar(await kuyruk.hepsi());
    setYerel(await kuyruk.yereldeUygulananlar());
    setSurum((s) => s + 1);
  }, []);

  useEffect(() => { kuyruguOku(); }, [kuyruguOku]);

  const paketYenile = useCallback(async () => {
    const [p, e] = await Promise.all([api.paket(), api.etiketler()]);
    setPaket(p);
    setEtiketler(e);
    setSaatFarki(Date.parse(p.sunucuZamani) - Date.now());
    kv.yaz('paket', JSON.stringify(p));
    kv.yaz('etiketler', JSON.stringify(e));
  }, []);

  const senkronla = useCallback(async () => {
    if (senkronKilidi.current) return [];
    senkronKilidi.current = true;
    setSenkronda(true);
    try {
      const bekleyen = await kuyruk.bekleyenler();
      const sonuclar: OlaySonucu[] = [];
      for (let i = 0; i < bekleyen.length; i += 200) {
        const parca = await api.senkron(bekleyen.slice(i, i + 200).map((s) => s.olay));
        for (const r of parca) await kuyruk.sonucYaz(r);
        sonuclar.push(...parca);
      }
      const an = new Date().toISOString();
      setSonSenkron(an);
      kv.yaz('sonSenkron', an);
      await paketYenile().catch(() => {});
      return sonuclar;
    } finally {
      senkronKilidi.current = false;
      setSenkronda(false);
      await kuyruguOku();
    }
  }, [paketYenile, kuyruguOku]);

  // Bağlantı yoklaması: çevrimdışıdan çevrimiçine geçişte kuyruk kendiliğinden boşalır.
  const oncekiCevrimici = useRef(false);
  useEffect(() => {
    if (!oturum) return;
    let iptal = false;
    const yokla = async () => {
      let ok = false;
      if (!ucakModu) {
        try { await api.saglik(); ok = true; } catch { ok = false; }
      }
      if (iptal) return;
      setCevrimici(ok);
      if (ok && !oncekiCevrimici.current) {
        senkronla().catch(() => {});
      }
      oncekiCevrimici.current = ok;
    };
    yokla();
    const t = setInterval(yokla, 4000);
    return () => { iptal = true; clearInterval(t); };
  }, [oturum, ucakModu, senkronla]);

  // Çevrimiçiyken paket 15 sn'de bir tazelenir (hekimin order değişikliği servis listesine düşsün).
  useEffect(() => {
    if (!oturum || !cevrimici) return;
    const t = setInterval(() => paketYenile().catch(() => {}), 15000);
    return () => clearInterval(t);
  }, [oturum, cevrimici, paketYenile]);

  const giris = useCallback(async (kullaniciAdi: string) => {
    const o = await api.giris(kullaniciAdi, DEMO_SIFRE);
    tokenAyarla(o.token);
    kv.yaz('oturum', JSON.stringify(o));
    setOturum(o);
    setCevrimici(true);
    oncekiCevrimici.current = true;
    await paketYenile();
  }, [paketYenile]);

  const cikis = useCallback(async () => {
    tokenAyarla(null);
    kv.sil('oturum');
    setOturum(null);
  }, []);

  const kaydet = useCallback(async (y: YeniOlay): Promise<KayitSonucu> => {
    const olay: UygulamaOlayi = {
      id: uuidv7(y.okumaAni), planliDozId: y.dozId, orderSurum: y.orderSurum, bileklikKodu: y.bileklikKodu, karekod: y.karekod,
      onayQr: y.onayQr, cihazId: cihaz, cihazSira: sonrakiSira(), cihazZamani: new Date(y.okumaAni).toISOString(), gerekce: y.gerekce,
    };
    const kanal = cevrimici && !ucakModu ? 'Anlik' : 'Kuyruk';
    await kuyruk.ekle({ id: olay.id, dozId: y.dozId, hastaId: y.hastaId, hasta: y.hasta, ilac: y.ilac, olay, kanal });
    if (kanal === 'Kuyruk') {
      await kuyruguOku();
      return { olay, kanal, sonuc: null };
    }
    try {
      const r = await api.uygula(olay);
      await kuyruk.sonucYaz(r);
      paketYenile().catch(() => {});
      return { olay, kanal, sonuc: r };
    } catch (e) {
      if (agHatasiMi(e)) {
        // Gönderim sırasında bağlantı koptu: olay kaybolmaz, kuyrukta bekler.
        await kuyruk.kuyrugaDevret(olay.id);
        setCevrimici(false);
        oncekiCevrimici.current = false;
        return { olay, kanal: 'Kuyruk', sonuc: null };
      }
      const h = e as ApiHatasi;
      const r: OlaySonucu = { id: olay.id, sonuc: 'Reddedildi', neden: h.kod ?? `HTTP_${h.durum}`, aciklama: h.message, sunucuZamani: new Date().toISOString(), tekrar: false, kontroller: null, ozet: null };
      await kuyruk.sonucYaz(r);
      return { olay, kanal, sonuc: r };
    } finally {
      await kuyruguOku();
    }
  }, [cihaz, cevrimici, ucakModu, kuyruguOku, paketYenile]);

  const ucakModuAyarla = useCallback((acik: boolean) => {
    kv.yaz('ucak', acik ? '1' : '0');
    setUcakModu(acik);
    if (acik) { setCevrimici(false); oncekiCevrimici.current = false; }
  }, []);

  const deger: Durum = {
    oturum, paket, etiketler, cevrimici: cevrimici && !ucakModu, ucakModu, senkronda,
    bekleyen: satirlar.filter((s) => s.durum === 'Kuyrukta').length,
    karantina: satirlar.filter((s) => s.durum === 'Karantina').length,
    sonSenkron, yerelUygulanan, saatFarkiMs, cihaz, surum,
    giris, cikis, paketYenile, senkronla, kaydet, ucakModuAyarla,
  };
  return <Baglam.Provider value={deger}>{children}</Baglam.Provider>;
}

/** Senkron ekranı için tüm yerel satırlar. */
export function useKuyrukSatirlari() {
  const { surum } = useDurum();
  const [s, setS] = useState<KuyrukSatiri[]>([]);
  useEffect(() => { kuyruk.hepsi().then(setS); }, [surum]);
  return s;
}
